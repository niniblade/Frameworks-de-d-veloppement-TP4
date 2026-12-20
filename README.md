# Compte Rendu — TP4 : Architecture en couches, Repository générique et Identity

**Projet** : `AspCoreFirstApp` (.NET 8, ASP.NET Core MVC)  
**Environnement** : CachyOS, Fish shell, Docker (`sqlserver` & `mongo`), EF Core 8, ASP.NET Core Identity  

---

## I. Architecture à base de services et Repository générique

### Q1. Pourquoi `AddScoped(typeof(IGenericRepository<>), typeof(GenericRepository<>))` lève-t-il une `InvalidOperationException` ?

Lorsque l'on enregistre :
```csharp
builder.Services.AddScoped(typeof(IGenericRepository<>), typeof(GenericRepository<>));
```
le conteneur d'injection de dépendances (DI) essaie d'instancier `GenericRepository<T>(DbContext context)`. Or, notre solution possède **deux `DbContext` distincts** (`ApplicationDbContext` pour le catalogue et `RentalDbContext` pour les locations) et **aucun** `DbContext` générique nu n'est enregistré dans le conteneur DI.

L'application lève donc :
> `InvalidOperationException: Unable to resolve service for type 'Microsoft.EntityFrameworkCore.DbContext' while attempting to activate 'GenericRepository<...>'`

**Solution retenue** : paramétrer l'implémentation par le type du contexte :
```csharp
public class GenericRepository<T, TContext> : IGenericRepository<T>
    where T : class
    where TContext : DbContext
```
et l'enregistrer explicitement par entité dans `Program.cs` :
```csharp
builder.Services.AddScoped<IGenericRepository<Genre>, GenericRepository<Genre, ApplicationDbContext>>();
builder.Services.AddScoped<IGenericRepository<Customer>, GenericRepository<Customer, RentalDbContext>>();
builder.Services.AddScoped<IGenericRepository<Rental>, GenericRepository<Rental, RentalDbContext>>();
builder.Services.AddScoped<IGenericRepository<MembershipType>, GenericRepository<MembershipType, RentalDbContext>>();
```

**Justification par rapport aux alternatives** :
* Par rapport à `IGenericRepository<T, TContext>`, garder `IGenericRepository<T>` à un seul paramètre évite de faire fuiter le type EF Core (`DbContext`) dans la couche **Service**.
* Par rapport à la création d'un repository spécifique par table (même pour des CRUD simples), `GenericRepository<T, TContext>` élimine la duplication de code tout en conservant une résolution DI sûre à la compilation.

---

### Q2. Où appeler `SaveChangesAsync()` : Repository, Service, ou Unit of Work ?

Il faut appeler `SaveChangesAsync()` dans la couche **Service** (ou dans un **Unit of Work** qui regroupe plusieurs repositories sur un même `DbContext`).

* **Pourquoi pas dans chaque méthode du Repository ?** Parce qu'une opération métier peut nécessiter plusieurs écritures (ex. modifier deux entités liées). Appeler `SaveChangesAsync()` dans `AddAsync` ou `Update` provoque des commits partiels et empêche l'atomicité transactionnelle.
* **Dans le Service / Unit of Work** : toutes les modifications d'un même contexte sont validées en une seule transaction SQL atomique.

---

### Q3. Pourquoi `IReviewRepository` (MongoDB) ne doit-il pas hériter d'`IGenericRepository<T>` ?

`IGenericRepository<T>` est conçu autour d'EF Core et du modèle relationnel :
* `IQueryable<T>` et `Expression<Func<T, bool>>` traduits en SQL.
* `Update` et `SaveChangesAsync()` liés au `ChangeTracker` d'EF Core.

MongoDB fonctionne différemment :
* Il utilise `IMongoCollection<T>` (base orientée documents, écritures immédiates sans `ChangeTracker`).
* Ses requêtes et agrégations passent par le driver MongoDB, pas par LINQ-to-SQL/EF.

Faire hériter `IReviewRepository` de `IGenericRepository<MovieReview>` violerait le **principe de ségrégation des interfaces (ISP)** (méthodes inutilisables ou `NotImplementedException`) et le **principe de substitution de Liskov (LSP)**.

---

### Requêtes LINQ (n°4) : `ToQueryString()` — Exécution différée vs `ToList()` trop tôt

* **Version correcte (exécution différée)** : `Where`, `OrderBy`, `Skip` et `Take` sont chaînés sur `IQueryable<Movie>` **avant** `ToListAsync()`. Le SQL généré par SQL Server applique la pagination directement côté serveur :
  ```sql
  SELECT [m].[Id], [m].[GenreId], [m].[IsAvailable], [m].[Name], [m].[RowVersion], [g].[Id], [g].[Name]
  FROM [Movies] AS [m]
  INNER JOIN [Genres] AS [g] ON [m].[GenreId] = [g].[Id]
  WHERE [m].[GenreId] = @__genreId_0 AND [m].[IsAvailable] = CAST(1 AS bit)
  ORDER BY [m].[Name]
  OFFSET @__p_1 ROWS FETCH NEXT @__p_2 ROWS ONLY
  ```
* **Version incorrecte (`ToList()` trop tôt)** : appeler `ToListAsync()` avant `Skip/Take` supprime les clauses `OFFSET ... FETCH NEXT` du SQL. SQL Server renvoie **toutes** les lignes de la table en mémoire RAM, puis le tri et la pagination sont exécutés côté serveur web (très coûteux en mémoire et en bande passante).

---

### Q4. Pourquoi une jointure LINQ entre `RentalDbContext` et `CatalogDbContext` est-elle impossible en un seul SQL ? Quelle stratégie adopter ?

`Rental` se trouve dans `CinemaRentalDb` (`RentalDbContext`) et `Movie` dans `CinemaDb` (`ApplicationDbContext`). Ce sont **deux connexions et deux bases SQL distinctes** : EF Core ne peut pas traduire un `join` LINQ inter-contextes en une seule requête SQL.

**Stratégie en deux requêtes (évite le problème N+1)** :
1. Récupérer les locations du client depuis `RentalDbContext`.
2. Extraire la liste distincte des `MovieId` (`rentals.Select(r => r.MovieId).Distinct().ToList()`), puis charger **en une seule requête groupée** tous les titres correspondants depuis `ApplicationDbContext` :
   ```csharp
   var titleMap = await _movieRepo.Query()
       .AsNoTracking()
       .Where(m => movieIds.Contains(m.Id))
       .ToDictionaryAsync(m => m.Id, m => m.Name);
   ```

Cela évite le **N+1** (qui consisterait à exécuter une requête `GetByIdAsync(r.MovieId)` à l'intérieur d'une boucle pour chaque location).

---

### Q5. Que se passe-t-il si `MovieService` est enregistré en `Singleton` ? (Captive Dependency)

`MovieService` dépend de `IMovieRepository`, qui dépend d'`ApplicationDbContext` (enregistré en **`Scoped`**, une instance par requête HTTP).

En développement (validation des scopes activée par défaut), enregistrer `MovieService` en `Singleton` lève immédiatement une exception au démarrage :
> `InvalidOperationException: Cannot consume scoped service 'ApplicationDbContext' from singleton 'IMovieService'.`

**Notion de *captive dependency*** : si la validation de scope était désactivée, le `Singleton` *capturerait* la première instance du `DbContext` scoped pour toute la durée de vie de l'application. Cela entraînerait :
* Des erreurs de concurrence (EF Core `DbContext` n'est pas thread-safe).
* Des données périmées et des fuites mémoire dans le `ChangeTracker`.

---

## II. Identity : utilisateurs, rôles et autorisation

### Q6. Où placer Identity ? Choix et justification

Nous avons choisi la **3ᵉ option : un contexte dédié `AppIdentityDbContext` (`CinemaIdentityDb`)**.

* **Séparation des responsabilités** : `ApplicationDbContext` gère le catalogue, `RentalDbContext` gère les clients/locations, et `AppIdentityDbContext` gère uniquement l'authentification et les rôles (`AspNet*`).
* **Maintenance et sécurité** : les migrations Identity évoluent indépendamment du domaine métier et les permissions d'accès aux comptes utilisateurs peuvent être isolées.
* **Absence de clé étrangère sur `ApplicationUser.CustomerId`** : SQL Server ne permet pas de contrainte `FOREIGN KEY` entre deux bases différentes (`CinemaIdentityDb` et `CinemaRentalDb`). `CustomerId` est donc une **référence logique** maintenue par le code applicatif.

---

### Q7. Que se passe-t-il si l'on inverse `app.UseAuthentication()` et `app.UseAuthorization()` ?

L'autorisation s'exécute **avant** que le middleware d'authentification ne lise le cookie de session pour remplir `HttpContext.User`.

**Comportement observé** : même lorsqu'un utilisateur est connecté, `HttpContext.User` est encore anonyme au moment où `[Authorize]` s'exécute. Toutes les routes protégées redirigent systématiquement vers `/Identity/Account/Login` (HTTP `302`).

---

### Q8. Deux écritures (utilisateur Identity + `Customer`) lors de l'inscription : que faire si la seconde échoue ?

Si la création de l'`ApplicationUser` réussit mais que l'insertion du `Customer` dans `RentalDbContext` échoue, on obtient un compte orphelin (`CustomerId == null`).

**Deux stratégies possibles** :
1. **Compensation (implémentée dans `Register.cshtml.cs`)** : dans le bloc `catch`, on supprime immédiatement l'utilisateur Identity nouvellement créé via `await _userManager.DeleteAsync(user);` et on affiche une erreur sur le formulaire d'inscription.
2. **Création paresseuse (*lazy creation*)** : laisser l'inscription réussir avec `CustomerId = null`, et créer le `Customer` automatiquement lors de la première location si nécessaire.

La **compensation** garantit qu'aucun compte utilisateur incomplet ne reste dans `AspNetUsers`.

---

### Q9. Différence HTTP entre un utilisateur non connecté et un utilisateur connecté sans le rôle `Admin` sur `[Authorize(Roles = "Admin")]`

Avec l'authentification par cookie d'ASP.NET Core Identity sur des pages MVC :
* **Utilisateur non connecté (anonyme)** : redirection HTTP **`302 Found`** vers `/Identity/Account/Login?ReturnUrl=...` (équivalent sémantique **`401 Unauthorized`**).
* **Utilisateur connecté avec le rôle `Customer` (sans le rôle `Admin`)** : redirection HTTP **`302 Found`** vers `/Identity/Account/AccessDenied?ReturnUrl=...` (équivalent sémantique **`403 Forbidden`**).

---

### Q10. Concurrence sur la location (`RowVersion` et `DbUpdateConcurrencyException`)

**Scénario de race condition** :
1. Le client A lit le film #1 → `IsAvailable == true`.
2. Avant que A ne sauvegarde, le client B lit aussi le film #1 → `IsAvailable == true`.
3. A et B passent tous les deux `IsAvailable = false` et créent une ligne `Rental` → le film est loué **deux fois**.

**Protection implémentée** :
* Ajout de `[Timestamp] public byte[]? RowVersion { get; set; }` sur `Movie`.
* Dans `RentalService.RentMovieAsync`, on met à jour `Movie.IsAvailable = false` **avant** d'insérer le `Rental`.
* EF Core génère un `UPDATE ... WHERE [Id] = @p0 AND [RowVersion] = @p1`.
* Pour le second client, 0 ligne est modifiée : EF Core lève **`DbUpdateConcurrencyException`**, que le service intercepte pour retourner un refus métier propre sans créer de seconde location.

---

### Q11. Faille de sécurité sur `Rental/Details/{id}` (IDOR)

**Vulnérabilité** : sans contrôle de propriété, un client authentifié peut modifier l'identifiant dans l'URL (`/Rental/Details/1` → `/Rental/Details/2`) pour consulter la location d'un autre client. Cette faille s'appelle **IDOR (*Insecure Direct Object Reference*)** / **BOLA (*Broken Object Level Authorization*)**.

**Correction (côté service)** : dans `RentalService.GetRentalDetailsAsync`, on vérifie que l'utilisateur courant est soit **administrateur**, soit **propriétaire** (`rental.CustomerId == currentCustomerId`). Sinon, le service signale un accès interdit et le contrôleur renvoie `Forbid()` (HTTP `403` / page `AccessDenied`).

---

## III. Matrice d'autorisation et scénarios vérifiés

| Ressource | Règle d'accès | Comportement vérifié |
| :--- | :--- | :--- |
| Liste et détails des films (`/Movie`) | `[AllowAnonymous]` | HTTP `200`, pas de lien « Mes locations » en anonyme |
| Création / édition / suppression (`Movie`, `Genre`) | `[Authorize(Roles = "Admin")]` | Anonyme → Login (`302`), Client → AccessDenied (`302`), Admin → OK |
| Louer un film & `/Rental/MesLocations` | `[Authorize]` | Anonyme → Login (`302`), Client → OK |
| Liste des utilisateurs (`/UserManagement`) | `[Authorize(Roles = "Admin")]` | Affiche e-mails, villes et rôles via `UserManager` |


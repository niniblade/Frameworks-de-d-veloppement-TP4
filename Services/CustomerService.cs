using Microsoft.EntityFrameworkCore;
using AspCoreFirstApp.Models;
using AspCoreFirstApp.Repositories;

namespace AspCoreFirstApp.Services
{
    public interface ICustomerService
    {
        Task<List<CustomerIndexViewModel>> GetIndexProjectionAsync();
        Task<List<MembershipType>> GetMembershipTypesAsync();
        Task<Customer> CreateAsync(Customer customer);
        Task<Customer?> GetByIdAsync(int id);
        Task DeleteAsync(int id);
        Task<List<Customer>> GetAllAsync();
    }

    public class CustomerService : ICustomerService
    {
        private readonly IGenericRepository<Customer> _customerRepo;
        private readonly IGenericRepository<MembershipType> _membershipRepo;

        public CustomerService(
            IGenericRepository<Customer> customerRepo,
            IGenericRepository<MembershipType> membershipRepo)
        {
            _customerRepo = customerRepo;
            _membershipRepo = membershipRepo;
        }

        public async Task<List<CustomerIndexViewModel>> GetIndexProjectionAsync()
            => await _customerRepo.Query()
                .AsNoTracking()
                .OrderBy(c => c.Name)
                .Select(c => new CustomerIndexViewModel
                {
                    Name = c.Name,
                    Email = c.Email,
                    MembershipName = c.MembershipType != null ? c.MembershipType.Name : "",
                    DiscountPercent = c.MembershipType != null ? c.MembershipType.DiscountPercent : 0
                })
                .ToListAsync();

        public async Task<List<MembershipType>> GetMembershipTypesAsync()
            => await _membershipRepo.Query().AsNoTracking().OrderBy(m => m.Id).ToListAsync();

        public async Task<Customer> CreateAsync(Customer customer)
        {
            await _customerRepo.AddAsync(customer);
            await _customerRepo.SaveChangesAsync();
            return customer;
        }

        public async Task<Customer?> GetByIdAsync(int id)
            => await _customerRepo.GetByIdAsync(id);

        public async Task DeleteAsync(int id)
        {
            var c = await _customerRepo.GetByIdAsync(id);
            if (c != null)
            {
                _customerRepo.Remove(c);
                await _customerRepo.SaveChangesAsync();
            }
        }

        public async Task<List<Customer>> GetAllAsync()
            => await _customerRepo.Query().AsNoTracking().OrderBy(c => c.Name).ToListAsync();
    }
}
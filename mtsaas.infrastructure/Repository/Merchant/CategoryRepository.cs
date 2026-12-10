using Core.Entities.Merchant;
using Infrastructure.Interfaces.Merchant;
using Infrastructure.Persistence.Data;

namespace Infrastructure.Repository.Merchant
{
    public class CategoryRepository(ApplicationDBContext context) : GenericRepository<Category>(context), ICategoryRepository
    {
    }
}

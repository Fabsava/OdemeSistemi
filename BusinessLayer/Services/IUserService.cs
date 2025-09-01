using EntityLayer.Entity;

namespace BusinessLayer.Services;

public interface IUserService
{
    void Add(ApplicationUser user);
    void Update(ApplicationUser user);
    void Delete(ApplicationUser user);
    ApplicationUser GetById(int id);
    List<ApplicationUser> GetAll();
}
using BusinessLayer.Services;
using DataAccessLayer.Abstract;
using EntityLayer.Entity;

namespace BusinessLayer.Manager;

public class UserManager : IUserService
{
    private readonly IUserDal _userDal;

    public UserManager(IUserDal userDal)
    {
        _userDal = userDal;
    }

    public void Add(ApplicationUser user) => _userDal.Insert(user);
    public void Update(ApplicationUser user) => _userDal.Update(user);
    public void Delete(ApplicationUser user) => _userDal.Delete(user);
    public ApplicationUser GetById(int id) => _userDal.GetById(id);
    public List<ApplicationUser> GetAll() => _userDal.GetAll();
}
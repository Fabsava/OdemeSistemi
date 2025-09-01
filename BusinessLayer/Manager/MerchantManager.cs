using BusinessLayer.Services;
using DataAccessLayer.Abstract;
using EntityLayer.Entity;

namespace BusinessLayer.Manager;

public class MerchantManager : IMerchantService
{
    private readonly IMerchantDal _merchantDal;

    public MerchantManager(IMerchantDal merchantDal)
    {
        _merchantDal = merchantDal;
    }

    public void Add(Merchant merchant) => _merchantDal.Insert(merchant);
    public void Update(Merchant merchant) => _merchantDal.Update(merchant);
    public void Delete(Merchant merchant) => _merchantDal.Delete(merchant);
    public Merchant GetById(int id) => _merchantDal.GetById(id);
    public List<Merchant> GetAll() => _merchantDal.GetAll();
}
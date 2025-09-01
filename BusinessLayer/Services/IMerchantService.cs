using EntityLayer.Entity;

namespace BusinessLayer.Services;

public interface IMerchantService
{
    void Add(Merchant merchant);
    void Update(Merchant merchant);
    void Delete(Merchant merchant);
    Merchant GetById(int id);
    List<Merchant> GetAll();
}
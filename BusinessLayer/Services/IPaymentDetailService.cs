using EntityLayer.Entity;

namespace BusinessLayer.Services;

public interface IPaymentDetailService
{
    void Add(PaymentDetail detail);
    void Update(PaymentDetail detail);
    void Delete(PaymentDetail detail);
    PaymentDetail GetById(int id);
    List<PaymentDetail> GetAll();
}
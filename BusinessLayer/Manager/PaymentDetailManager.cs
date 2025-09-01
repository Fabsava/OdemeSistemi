using BusinessLayer.Services;
using DataAccessLayer.Abstract;
using EntityLayer.Entity;

namespace BusinessLayer.Manager;

public class PaymentDetailManager : IPaymentDetailService
{
    private readonly IPaymentDetailDal _detailDal;

    public PaymentDetailManager(IPaymentDetailDal detailDal)
    {
        _detailDal = detailDal;
    }

    public void Add(PaymentDetail detail) => _detailDal.Insert(detail);
    public void Update(PaymentDetail detail) => _detailDal.Update(detail);
    public void Delete(PaymentDetail detail) => _detailDal.Delete(detail);
    public PaymentDetail GetById(int id) => _detailDal.GetById(id);
    public List<PaymentDetail> GetAll() => _detailDal.GetAll();
}
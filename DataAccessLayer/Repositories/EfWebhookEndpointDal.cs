using DataAccessLayer.Abstract;
using DataAccessLayer.Concrete.Context;
using EntityLayer.Entity;

namespace DataAccessLayer.Repositories;

public class EfWebhookEndpointDal : GenericRepository<WebhookEndpoint>, IWebhookEndpointDal
{
    public EfWebhookEndpointDal(PaymentContext context) : base(context) { }
}
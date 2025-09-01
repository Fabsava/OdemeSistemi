using static BusinessLayer.Models.PaymentDtos;

namespace BusinessLayer.Providers;

public interface IPaymentProviderResolver
{
    IPaymentProvider Resolve(PaymentProviderType type);
}
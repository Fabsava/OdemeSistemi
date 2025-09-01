using static BusinessLayer.Models.PaymentDtos;

namespace BusinessLayer.Providers;

public class PaymentProviderResolver : IPaymentProviderResolver
{
    private readonly IEnumerable<IPaymentProvider> _providers;
    public PaymentProviderResolver(IEnumerable<IPaymentProvider> providers) => _providers = providers;

    public IPaymentProvider Resolve(PaymentProviderType type)
    {
        var p = _providers.FirstOrDefault(x => x.Type == type);
        if (p is null) throw new InvalidOperationException($"Payment provider not registered: {type}");
        return p;
    }
}
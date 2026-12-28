using System.Net;
using System.Net.NetworkInformation;

namespace GripTriggerOSC;

static class LocalAddress
{
    /// <summary>Whether the address belongs to this computer. 0.0.0.0 is not a connectable target, so it does not count.</summary>
    public static bool IsLocal(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
            address = address.MapToIPv4();
        if (IPAddress.IsLoopback(address))
            return true;

        // Compare bytes instead of using Equals, because the ScopeId of IPv6 link-local addresses can differ.
        var bytes = address.GetAddressBytes();
        return NetworkInterface.GetAllNetworkInterfaces()
            .SelectMany(nic => nic.GetIPProperties().UnicastAddresses)
            .Any(info => info.Address.GetAddressBytes().AsSpan().SequenceEqual(bytes));
    }
}

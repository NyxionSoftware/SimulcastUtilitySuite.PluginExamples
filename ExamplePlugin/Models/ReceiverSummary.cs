namespace ExamplePlugin.Models
{
    public sealed record ReceiverSummary(Guid Id, string Name, string IpAddress, string ConnectionStatus, string ActivityStatus, string Channel);
}

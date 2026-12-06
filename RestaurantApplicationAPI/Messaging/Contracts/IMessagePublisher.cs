namespace RestaurantApplicationAPI.Messaging.Contracts
{
    public interface IMessagePublisher
    {
        Task PublishAsync(Guid messageId, string messageType, string payload, CancellationToken cancellationToken);
    }
}
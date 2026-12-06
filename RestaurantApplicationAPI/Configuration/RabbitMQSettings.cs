namespace RestaurantApplicationAPI.Configuration
{
    public class RabbitMQSettings
    {
        public string HostName { get; set; } = "localhost";

        public int Port { get; set; } = 5672;

        public string UserName { get; set; } = string.Empty;

        public string Password { get; set; } = string.Empty;

        public string ExchangeName { get; set; } = "restaurant.exchange";

        public string QueueName { get; set; } = "restaurant.order.placed";

        public string RoutingKey { get; set; } = "order.placed";

        public string RetryExchangeName { get; set; } = "restaurant.retry.exchange";
        public string RetryQueueName { get; set; } = "restaurant.order.retry";
        public string RetryRoutingKey { get; set; } = "order.retry";

        public string DeadLetterExchangeName { get; set; } = "restaurant.dead.exchange";
        public string DeadLetterQueueName { get; set; } = "restaurant.order.dead";
        public string DeadLetterRoutingKey { get; set; } = "order.dead";

        public int RetryDelayMilliseconds { get; set; } = 30000;
        public int MaxRetryCount { get; set; } = 3;
    }
}
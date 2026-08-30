using Confluent.Kafka;
using MongoDB.Driver;
using Prometheus;
using Service.Models;
using Service2.Models;
using System.Diagnostics.Metrics;
using System.Text.Json;

namespace Service.Models
{
    public class UserValidationConsumer : BackgroundService
    {
        private IMongoCollection<User>? _users;
        private IConsumer<Ignore, string>? _consumer;
        private static readonly Counter KafkaMessagesReceived =
            Metrics.CreateCounter("user_kafka_messages_received_total2", "");
        private static readonly Counter KafkaMessagesRejected =
           Metrics.CreateCounter("user_kafka_messages_rejected", "");

        public UserValidationConsumer()
        {
            var client = new MongoClient("mongodb://localhost:27017");
            var db = client.GetDatabase("Numismatic_Club");
            _users = db.GetCollection<User>("Users");
        }

        protected override Task ExecuteAsync(CancellationToken stoppingToken)
        {
            return Task.Run(() => Run(stoppingToken), stoppingToken);
        }

        private void Run(CancellationToken stoppingToken)
        {
            try
            {
                var config = new ConsumerConfig
                {
                    BootstrapServers = "localhost:9092",
                    GroupId = "user-service",
                    AutoOffsetReset = AutoOffsetReset.Earliest,
                    EnableAutoCommit = true
                };

                _consumer = new ConsumerBuilder<Ignore, string>(config)
                    .SetErrorHandler((_, e) =>
                    {
                        Console.WriteLine($"Ошибка: {e.Reason}");
                    })
                    .Build();

                _consumer.Subscribe("money-validation-response");



                while (!stoppingToken.IsCancellationRequested)
                {
                    var result = _consumer.Consume(TimeSpan.FromSeconds(1));

                    if (result?.Message?.Value == null)
                        continue;

                    KafkaMessagesReceived.Inc();

                    var response =
                        JsonSerializer.Deserialize<MoneyValidationResponse>(
                            result.Message.Value);

                    if (response == null)
                        continue;

                    var validMoney =
                        response.ValidMoneyIds ?? new List<string>();

                    var success = validMoney.Any();

                    if (!success)
                        KafkaMessagesRejected.Inc();

                    Console.WriteLine(
                        $"Проверка существования денег в базе для пользователя: " +
                        $"{response.UserId} Результат:{success}");

                    if (validMoney.Any())
                    {
                        var availableMoney = new List<string>();

                        foreach (var moneyId in validMoney)
                        {
                            var overlapExists = _users.Find(x =>
                                x.Id != response.UserId &&
                                x.Money_Collection.Contains(moneyId)
                            ).Any();

                            if (!overlapExists)
                            {
                                availableMoney.Add(moneyId);
                            }
                        }

                        var update = Builders<User>.Update
                            .Set(x => x.Money_Collection, availableMoney);

                        _users.UpdateOne(
                            x => x.Id == response.UserId,
                            update);

                        Console.WriteLine(
                            $"Пользователь {response.UserId}: " +
                            $"добавлено {availableMoney.Count} монет");
                    }
                }
            }
            finally
            {
                _consumer?.Close();
            }
        }
    }
}
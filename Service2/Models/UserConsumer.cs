using Confluent.Kafka;
using MongoDB.Driver;
using Prometheus;
using Service.Models;
using System.Text.Json;

namespace Service.Models
{
    public class UserValidationConsumer : BackgroundService
    {
        private readonly IMongoCollection<User> _users;
        private IConsumer<Ignore, string>? _consumer;

        private static readonly Counter KafkaMessagesReceived =
            Metrics.CreateCounter(
                "user_kafka_messages_received_total2",
                "Количество полученных сообщений Kafka");

        private static readonly Counter KafkaMessagesRejected =
            Metrics.CreateCounter(
                "user_kafka_messages_rejected",
                "Количество отклоненных сообщений Kafka");

        public UserValidationConsumer()
        {
            var client = new MongoClient("mongodb://mongodb:27017");
            var db = client.GetDatabase("Numismatic_Club");

            _users = db.GetCollection<User>("Users");
        }

        protected override Task ExecuteAsync(
     CancellationToken stoppingToken)
        {
            return Task.Run(
                () => RunConsumer(stoppingToken),
                stoppingToken);
        }

        private async Task RunConsumer(
            CancellationToken stoppingToken)
        {
            var config = new ConsumerConfig
            {
                BootstrapServers = "kafka:9092",
                GroupId = "user-service",
                AutoOffsetReset = AutoOffsetReset.Earliest,
                EnableAutoCommit = true
            };

            try
            {
                _consumer = new ConsumerBuilder<Ignore, string>(config)
                    .SetErrorHandler((_, e) =>
                    {
                        Console.WriteLine(
                            $"Kafka error: {e.Code} - {e.Reason}");
                    })
                    .Build();

                _consumer.Subscribe("money-validation-response");

                Console.WriteLine(
                    "UserValidationConsumer запущен. " +
                    "Ожидание сообщений Kafka...");

                while (!stoppingToken.IsCancellationRequested)
                {
                    try
                    {
                        var result = _consumer.Consume(
                            TimeSpan.FromSeconds(1));

                        if (result?.Message?.Value == null)
                            continue;

                        KafkaMessagesReceived.Inc();

                        MoneyValidationResponse? response;

                        try
                        {
                            response =
                                JsonSerializer.Deserialize<MoneyValidationResponse>(
                                    result.Message.Value);
                        }
                        catch (JsonException ex)
                        {
                            Console.WriteLine(
                                $"Ошибка десериализации Kafka-сообщения: {ex.Message}");

                            KafkaMessagesRejected.Inc();
                            continue;
                        }

                        if (response == null)
                        {
                            KafkaMessagesRejected.Inc();
                            continue;
                        }

                        var validMoney =
                            response.ValidMoneyIds ??
                            new List<string>();

                        var success = validMoney.Any();

                        if (!success)
                            KafkaMessagesRejected.Inc();

                        Console.WriteLine(
                            $"Проверка существования денег в базе " +
                            $"для пользователя: {response.UserId}. " +
                            $"Результат: {success}");

                        if (!validMoney.Any())
                            continue;

                        var availableMoney = new List<string>();

                        foreach (var moneyId in validMoney)
                        {
                            var overlapExists = await _users
                                .Find(x =>
                                    x.Id != response.UserId &&
                                    x.Money_Collection.Contains(moneyId))
                                .AnyAsync(stoppingToken);

                            if (!overlapExists)
                            {
                                availableMoney.Add(moneyId);
                            }
                        }

                        var update =
                            Builders<User>.Update
                                .Set(
                                    x => x.Money_Collection,
                                    availableMoney);

                        await _users.UpdateOneAsync(
                            x => x.Id == response.UserId,
                            update,
                            cancellationToken: stoppingToken);

                        Console.WriteLine(
                            $"Пользователь {response.UserId}: " +
                            $"добавлено {availableMoney.Count} монет");
                    }
                    catch (ConsumeException ex)
                    {
                        Console.WriteLine(
                            $"Ошибка Kafka Consume: " +
                            $"{ex.Error.Code} - {ex.Error.Reason}");
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine(
                            $"Ошибка UserValidationConsumer: " +
                            $"{ex.GetType().Name}: {ex.Message}");

                        try
                        {
                            await Task.Delay(
                                TimeSpan.FromSeconds(1),
                                stoppingToken);
                        }
                        catch (OperationCanceledException)
                        {
                            break;
                        }
                    }
                }
            }
            catch (OperationCanceledException)
            {
               
            }
            catch (Exception ex)
            {
                Console.WriteLine(
                    $"Критическая ошибка UserValidationConsumer: " +
                    $"{ex.GetType().Name}: {ex.Message}");
            }
            finally
            {
                try
                {
                    _consumer?.Close();
                    _consumer?.Dispose();
                }
                catch
                {
                }

                Console.WriteLine(
                    "UserValidationConsumer остановлен.");
            }
        }
    }
}

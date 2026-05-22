using Confluent.Kafka;
using MongoDB.Driver;
using Prometheus;
using System.Text.Json;

namespace Service.Models
{
    public class MoneyConsumer : BackgroundService
    {


        

        private readonly IProducer<Null, string> _producer;
        private IMongoCollection<Money>? _moneyCollection;
        private IConsumer<Ignore, string>? _consumer;
         private static readonly Counter KafkaMessagesReceived =
            Metrics.CreateCounter("user_kafka_messages_received", "");
        private static readonly Counter KafkaMessagesRejected =
           Metrics.CreateCounter("user_kafka_messages_rejected", "");
        private static readonly Counter KafkaMessagesSent =
           Metrics.CreateCounter("user_kafka_messages_sent", "");

        public MoneyConsumer(IProducer<Null, string> producer)
        {
            _producer = producer;
        }

        protected override Task ExecuteAsync(CancellationToken stoppingToken)
        {
            return Task.Run(() => Run(stoppingToken), stoppingToken);
        }

        private void Run(CancellationToken stoppingToken)
        {
            var client = new MongoClient("mongodb://localhost:27017");
            var db = client.GetDatabase("Numismatic_Club");
            _moneyCollection = db.GetCollection<Money>("Money");

            var config = new ConsumerConfig
            {
                BootstrapServers = "localhost:9092",
                GroupId = "money-service",
                AutoOffsetReset = AutoOffsetReset.Earliest,
                EnableAutoCommit = true
            };

            _consumer = new ConsumerBuilder<Ignore, string>(config)
                .SetErrorHandler((_, e) =>
                {
                    Console.WriteLine($"Kafka error: {e.Reason}");
                })
                .Build();

            _consumer.Subscribe("money-validation-request");

            

            try
            {
                while (!stoppingToken.IsCancellationRequested)
                {
                    var result = _consumer.Consume(TimeSpan.FromSeconds(1));

                    if (result == null || string.IsNullOrWhiteSpace(result.Message?.Value))
                        continue;
                    KafkaMessagesReceived.Inc();
           



        MoneyValidationRequest? request;
                    try
                    {
                        request = JsonSerializer.Deserialize<MoneyValidationRequest>(result.Message.Value);
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"Ошибка: {ex.Message}");
                        continue;
                    }

                    if (request?.MoneyIds == null)
                        continue;

                    var validIds = new List<string>();
                    var invalidIds = new List<string>();

                    foreach (var id in request.MoneyIds)
                    {
                        var exists = _moneyCollection!
                            .Find(x => x.Id == id)
                            .Any();

                        if (exists)
                        {
                            validIds.Add(id);
                        }
                        else
                        {
                            invalidIds.Add(id);
                            
                        }
                    }

                    var response = new MoneyValidationResponse
                    {
                        RequestId = request.RequestId,
                        UserId = request.UserId,
                       
                        MoneyIds = request.MoneyIds,
                        ValidMoneyIds = validIds,
                        InvalidMoneyIds = invalidIds
                    };

                    _producer.Produce(
                        "money-validation-response",
                        new Message<Null, string>
                        {
                            Value = JsonSerializer.Serialize(response)
                        });
                    KafkaMessagesSent.Inc();


                    var success = validIds.Any();
                    if (success == false) KafkaMessagesRejected.Inc();
                    Console.WriteLine($"Проверка существования денег в базе для пользователя {request.UserId}  результат:{success}");
                }
            }
            catch (Exception ex)
            {
                
                Console.WriteLine($"Ошибка: {ex}");
            }
            finally
            {
                _consumer?.Close();
            }
        }
    }
}

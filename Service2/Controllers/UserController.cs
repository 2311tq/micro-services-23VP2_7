using Confluent.Kafka;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Distributed;
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Driver;
using Prometheus;
using Service.Models;
using StackExchange.Redis;
using System.Net.Http;
using System.Security.Claims;
using System.Text.Json;


namespace WebAPIApp.Controllers
{
    [ApiController]
    [Route("api/user")]
    public class UserController : ControllerBase
    {
        private readonly IMongoCollection<User> _userCollection;
        private readonly IDistributedCache _cache;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IProducer<Null, string> _producer;


        private static readonly Counter KafkaMessagesSent =
    Metrics.CreateCounter("user_kafka_messages_sent_total", "");



        private static readonly Counter RequestsTotal =
    Metrics.CreateCounter("api_requests_total2", "");
        private static readonly Gauge userCount =
    Metrics.CreateGauge(
        "user_collection_size",
        "");

        private static readonly Counter ErrorsTotal2 =
            Metrics.CreateCounter("api_errors_total2", "");
        private static readonly Counter UserRequests =
    Metrics.CreateCounter(
        "user_create_requests_total",
        "Всего запросов");

        private static readonly Counter KafkaRequests =
            Metrics.CreateCounter(
                "kafka_user_validation_requests_total",
                "Kafka requests");
        public class UserListDto
        {
            public string Id { get; set; }
            public string Name { get; set; }
            public string EMail { get; set; }
            [BsonElement("Money_Collection")]
            public List<string> Money_Collection { get; set; }
            public string Country { get; set; }

            public string UserName { get; set; }
        }
        public UserController(IDistributedCache cache, IHttpClientFactory httpClientFactory, IProducer<Null, string> producer)
        {
            _producer = producer;
            _cache = cache;
            _httpClientFactory = httpClientFactory;
            var client = new MongoClient("mongodb://mongodb:27017");
            var database = client.GetDatabase("Numismatic_Club");
            _userCollection = database.GetCollection<User>("Users");

            InitializeMetric();
        }
        private async Task InitializeMetric()
        {
            var count = await _userCollection.CountDocumentsAsync(_ => true);
            userCount.Set(count);
        }

        // GET api/user
        [HttpGet]
        public async Task<ActionResult<List<UserListDto>>> Get()
        {
            RequestsTotal.Inc();
            string cacheKey = "user_all";

            var cached = await _cache.GetStringAsync(cacheKey);
            if (cached != null)
            {
                var data = JsonSerializer.Deserialize<List<UserListDto>>(cached);
                return Ok(data);
            }
            var totalCount = await _userCollection.CountDocumentsAsync(_ => true);

            List<User> entities;

            if (totalCount > 1000)
            {
                entities = await _userCollection.Aggregate()
                    .Sample(1000)
                    .ToListAsync();
            }
            else
            {
                entities = await _userCollection.Find(_ => true).ToListAsync();
            }

            var result = entities.Select(u => new UserListDto
            {
                Id = u.Id,
                Name = u.Name,
                EMail = u.EMail,
                Money_Collection = u.Money_Collection,
                Country = u.Country,
                UserName = u.OwnerUserName
            }).ToList();
            var options = new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5)
            };
            await _cache.SetStringAsync(cacheKey, JsonSerializer.Serialize(result), options);

            return Ok(result);
        }

        // GET api/user/{id}
        [HttpGet("{id}")]
        public async Task<ActionResult<User_>> Get(string id)
        {
            RequestsTotal.Inc();


            {
                if (id.Length != 24)
                {
                    ErrorsTotal2.Inc();
                    return NotFound("id состоит из 24 символов");
                }
                string cacheKey = $"user_{id}";

                var cached = await _cache.GetStringAsync(cacheKey);
                if (cached != null)
                {
                    var data = JsonSerializer.Deserialize<User_>(cached);
                    return Ok(data);
                }
                var user = await _userCollection.Find(x => x.Id == id).FirstOrDefaultAsync();

                if (user == null)
                {
                    ErrorsTotal2.Inc();
                    return NotFound();
                }
                var result = new User_
                {
                    Name = user.Name,
                    EMail = user.EMail,
                    Country = user.Country,
                    Username = user.OwnerUserName,
                    Money_Collection = user.Money_Collection
                };
                var options = new DistributedCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5)
                };
                await _cache.SetStringAsync(cacheKey,
   JsonSerializer.Serialize(result),
   options);
                return Ok(result);
            }
        }

        [Authorize]
        // POST api/user
        [HttpPost]
        public async Task<ActionResult<User_>> Post([FromBody] User_ user)
        {
            RequestsTotal.Inc();

            if (user == null)
            {
                ErrorsTotal2.Inc();
                return BadRequest("Пустой объект");
            }

            if (string.IsNullOrWhiteSpace(user.Name))
            {
                ErrorsTotal2.Inc();
                return BadRequest("Имя обязательно");
            }

            if (string.IsNullOrWhiteSpace(user.EMail) ||
                !user.EMail.Contains("@"))
            {
                ErrorsTotal2.Inc();
                return BadRequest("Некорректный email");
            }

            if (string.IsNullOrWhiteSpace(user.Country))
            {
                ErrorsTotal2.Inc();
                return BadRequest("Страна обязательна");
            }

         

            var ids = user.Money_Collection

                .Select(x => x.Trim())
                .ToList();

            if (ids.Count != ids.Count())
            {
                ErrorsTotal2.Inc();
                return BadRequest("ID монет должны быть уникальны");
            }

            var httpClient = _httpClientFactory.CreateClient();

            foreach (var moneyId in ids)
            {
                if (moneyId.Length != 24)
                {
                    ErrorsTotal2.Inc();
                    return BadRequest($"Некорректный ID: {moneyId}");
                }
            }
            var userEntity = new User
            {
                Name = user.Name,
                EMail = user.EMail,
                Country = user.Country,
                Money_Collection = new List<string>(),
               
            };

            await _userCollection.InsertOneAsync(userEntity);
            var request = new MoneyValidationRequest
            {
                RequestId = Guid.NewGuid().ToString(),
                UserId = userEntity.Id,

                EMail = user.EMail,

                MoneyIds = user.Money_Collection
            };

            await _producer.ProduceAsync(
                "money-validation-request",
                new Message<Null, string>
                {
                    Value = JsonSerializer.Serialize(request)
                });
            KafkaMessagesSent.Inc();

            return Accepted(new { request.RequestId });

        }
        [Authorize]
        // PUT api/user/{id}
        [HttpPut("{id}")]
        public async Task<ActionResult> Put(
    string id,
    [FromBody] User_ updatedUser)
        {
            RequestsTotal.Inc();

            if (id.Length != 24)
            {
                ErrorsTotal2.Inc();
                return BadRequest("Некорректный ID пользователя");
            }

            if (updatedUser == null)
            {
                ErrorsTotal2.Inc();
                return BadRequest();
            }

            if (string.IsNullOrWhiteSpace(updatedUser.Name))
            {
                ErrorsTotal2.Inc();
                return BadRequest("Имя обязательно");
            }

            if (string.IsNullOrWhiteSpace(updatedUser.EMail) ||
                !updatedUser.EMail.Contains("@"))
            {
                ErrorsTotal2.Inc();
                return BadRequest("Некорректный email");
            }

            if (string.IsNullOrWhiteSpace(updatedUser.Country))
            {
                ErrorsTotal2.Inc();
                return BadRequest("Страна обязательна");
            }

            if (updatedUser.Money_Collection == null ||
     updatedUser.Money_Collection.Count == 0)
            {
                ErrorsTotal2.Inc();
                return BadRequest("Список монет пуст");
            }

            var ids = updatedUser.Money_Collection

                .Select(x => x.Trim())
                .ToList();

            if (ids.Count != ids.Count())
            {
                ErrorsTotal2.Inc();
                return BadRequest("ID монет должны быть уникальны");
            }

            var request = new MoneyValidationRequest
            {
                RequestId = Guid.NewGuid().ToString(),

                UserId = id,


                EMail = updatedUser.EMail,


                MoneyIds = ids
            };

            await _producer.ProduceAsync(
                "money-validation-request",
                new Message<Null, string>
                {
                    Value = JsonSerializer.Serialize(request)
                });

            return Accepted(new
            {
                message = "Проверка данных",
                request.RequestId
            });
        }
        [Authorize]
        // DELETE api/user/{id}
        [HttpDelete("{id}")]
        public async Task<ActionResult> Delete(string id)
        {
            RequestsTotal.Inc();

            if (id.Length != 24)
            {
                ErrorsTotal2.Inc();
                return NotFound("id состоит из 24 символов");
            }

            var result = await _userCollection.DeleteOneAsync(x => x.Id == id);

            if (result.DeletedCount == 0)
            {
                ErrorsTotal2.Inc();
                return NotFound();
            }



            await _cache.RemoveAsync($"user_{id}");
            await _cache.RemoveAsync("user_all");
            userCount.Dec();

            return Ok();
        }

        [Authorize]
        [HttpPost("money")]
        public async Task<IActionResult> AddMoneyToCollection(
    [FromBody] AddMoneyRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.MoneyId))
                return BadRequest("MoneyId не указан.");

            var userName = User.FindFirstValue(ClaimTypes.Name);

            if (string.IsNullOrWhiteSpace(userName))
                return Unauthorized();

            var update = Builders<User>.Update
                .AddToSet(x => x.Money_Collection, request.MoneyId);

            var result = await _userCollection.UpdateOneAsync(
                x => x.OwnerUserName == userName,
                update);

            if (result.MatchedCount == 0)
                return NotFound("Пользователь не найден.");

            return Ok();
        }

        [Authorize]
        [HttpDelete("money")]
        public async Task<IActionResult> RemoveMoneyFromCollection(
    [FromBody] RemoveMoneyRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.MoneyId))
                return BadRequest("MoneyId не указан.");

            var userName = User.FindFirstValue(ClaimTypes.Name);

            if (string.IsNullOrWhiteSpace(userName))
                return Unauthorized();

            var update = Builders<User>.Update
                .Pull(x => x.Money_Collection, request.MoneyId);

            var result = await _userCollection.UpdateOneAsync(
                x => x.OwnerUserName == userName,
                update);

            if (result.MatchedCount == 0)
                return NotFound("Пользователь не найден.");

            if (result.ModifiedCount == 0)
                return NotFound("Монета не найдена в коллекции.");

            return Ok();
        }





    }

}
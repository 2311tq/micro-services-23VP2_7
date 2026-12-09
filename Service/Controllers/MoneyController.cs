using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Distributed;
using MongoDB.Driver;
using Prometheus;
using Service.Models;
using System.Net.Http;
using System.Security.Claims;
using System.Text.Json;




namespace WebAPIApp.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class MoneyController : ControllerBase
    {
        private readonly IMongoCollection<Money> _moneyCollection;
        private readonly IDistributedCache _cache;
        private readonly IHttpClientFactory _httpClientFactory;
        private static readonly Gauge MoneyCount =
    Metrics.CreateGauge(
        "money_collection_size",
        "");
        private static readonly Gauge SuccessAuthorisations =
  Metrics.CreateGauge(
      "auth_complete",
      "");
        private static readonly Gauge FailedAuthorisations =
  Metrics.CreateGauge(
      "auth_failed",
      "");
        private static readonly Counter ErrorsTotal =
          Metrics.CreateCounter("api_errors_total", "");

        private static readonly Counter RequestsTotal =
  Metrics.CreateCounter("api_requests_total", "");


        public MoneyController(
            IDistributedCache cache,
            IHttpClientFactory httpClientFactory)
        {
            _cache = cache;
            _httpClientFactory = httpClientFactory;

            var client = new MongoClient("mongodb://mongodb:27017");
            var db = client.GetDatabase("Numismatic_Club");
            _moneyCollection = db.GetCollection<Money>("Money");

            MoneyCount.Set(_moneyCollection.CountDocuments(_ => true));
            InitializeMetric();
        }
        private async Task InitializeMetric()
        {
            var count = await _moneyCollection.CountDocumentsAsync(_ => true);
            MoneyCount.Set(count);

        }
        private string GetUserId()
        {
            return User.FindFirst(ClaimTypes.Name)?.Value;
        }

        public class MoneyDetailsDto
        {
            public string Id { get; set; }
            public string Name { get; set; }
            public int Year_of_creation { get; set; }
            public string Country { get; set; }
            public string OwnerUserName { get; set; }
        }
        



        // GET api/money
        [HttpGet]
        public async Task<ActionResult<Money>> Get()
        {
            RequestsTotal.Inc();
            string cacheKey = "money_all";

            var cached = await _cache.GetStringAsync(cacheKey);
            if (cached != null)
            {
                var data = JsonSerializer.Deserialize<object>(cached);
                return Ok(data);
            }
            var totalCount = await _moneyCollection.CountDocumentsAsync(_ => true);

            List<Money> entities;

            if (totalCount > 1000)
            {

                entities = await _moneyCollection.Aggregate()
                    .Sample(1000)
                    .ToListAsync();
            }
            else
            {

                entities = await _moneyCollection.Find(_ => true).ToListAsync();
            }

            var result = entities.Select(m => new
            {
                m.Id,
                m.Name,
                m.Year_of_creation,
                m.Country,
                m.OwnerUserName
            });
            var options = new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5)
            };


            await _cache.SetStringAsync(cacheKey, JsonSerializer.Serialize(result), options);

            return Ok(result);
        }



        // GET api/money/{id}
        [HttpGet("{id}")]
        public async Task<ActionResult<Money>> Get(string id)
        {
            RequestsTotal.Inc();

            if (string.IsNullOrWhiteSpace(id) || id.Length != 24)
            {
                ErrorsTotal.Inc();
                return BadRequest("id состоит из 24 символов");
            }

            string cacheKey = $"money_{id}";

            var cached = await _cache.GetStringAsync(cacheKey);

            if (cached != null)
            {
                var data = JsonSerializer.Deserialize<Money>(cached);

                if (data != null)
                    return Ok(data);
            }

            var money = await _moneyCollection
                .Find(x => x.Id == id)
                .FirstOrDefaultAsync();

            if (money == null)
            {
                ErrorsTotal.Inc();
                return NotFound("Монета не найдена");
            }

            var options = new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5)
            };

            await _cache.SetStringAsync(
                cacheKey,
                JsonSerializer.Serialize(money),
                options);

            return Ok(money);
        }
        [Authorize]
        // POST api/money
        [HttpPost]
        public async Task<ActionResult<Money_>> Post(
    [FromBody] Money_ moneyWithoutId)
        {
            RequestsTotal.Inc();

            try
            {
                if (moneyWithoutId == null)
                {
                    ErrorsTotal.Inc();
                    return BadRequest();
                }

                if (string.IsNullOrWhiteSpace(moneyWithoutId.Name))
                {
                    ErrorsTotal.Inc();
                    return BadRequest();
                }

                if (moneyWithoutId.Year_of_creation <= 0)
                {
                    ErrorsTotal.Inc();
                    return BadRequest();
                }

                if (string.IsNullOrWhiteSpace(moneyWithoutId.Country))
                {
                    ErrorsTotal.Inc();
                    return BadRequest();
                }

                var ownerUserName = User.FindFirstValue(ClaimTypes.Name);

                if (string.IsNullOrWhiteSpace(ownerUserName))
                {
                    ErrorsTotal.Inc();
                    return Unauthorized();
                }

                var money = new Money
                {
                    Name = moneyWithoutId.Name,
                    Year_of_creation = moneyWithoutId.Year_of_creation,
                    Country = moneyWithoutId.Country,
                    OwnerUserName = ownerUserName
                };

               
                await _moneyCollection.InsertOneAsync(money);

                
                var client = _httpClientFactory.CreateClient("UserService");

                var request = new HttpRequestMessage(
                    HttpMethod.Post,
                    "api/User/money");

                request.Content = JsonContent.Create(new
                {
                    MoneyId = money.Id
                });


                var authorization = Request.Headers.Authorization.ToString();

                if (!string.IsNullOrWhiteSpace(authorization))
                {
                    request.Headers.TryAddWithoutValidation(
                        "Authorization",
                        authorization);
                }

                var response = await client.SendAsync(request);

                var responseBody = await response.Content.ReadAsStringAsync();


                if (!response.IsSuccessStatusCode)
                {
                    ErrorsTotal.Inc();

                

                    return StatusCode(
                        StatusCodes.Status502BadGateway,
                        $"UserService вернул {(int)response.StatusCode}: {responseBody}");
                }

                await _cache.RemoveAsync("money_all");

                MoneyCount.Inc();

               
                var result = new Money_
                {
                    Name = money.Name,
                    Year_of_creation = money.Year_of_creation,
                    Country = money.Country
                };

                return CreatedAtAction(
                    nameof(Get),
                    new { id = money.Id },
                    result);
            }
            catch (Exception exception)
            {
                ErrorsTotal.Inc();
                Console.Error.WriteLine(exception.ToString());
                throw;
            }
        }
        [Authorize]
        // PUT api/money/{id}
        [HttpPut("{id}")]
        public async Task<ActionResult> Put(string id, [FromBody] Money_ moneyWithoutId)

        {


            RequestsTotal.Inc();
            if (id.Length != 24)
            {
                ErrorsTotal.Inc();
                return NotFound("id состоит из 24 символов");
            }

            {
                if (moneyWithoutId == null)
                {

                    return BadRequest();
                }


                var existingMoney = await _moneyCollection.Find(x => x.Id == id).FirstOrDefaultAsync();
                if (existingMoney == null)
                {

                    return NotFound();
                }
                var userId = User.FindFirst(ClaimTypes.Name)?.Value;

                
                if (existingMoney.OwnerUserName != userId)
                    return BadRequest("У вас отсутсвуют права на изменение данной монеты");

                var updatedMoney = new Money
                {
                    Id = id,
                    Name = moneyWithoutId.Name,
                    Year_of_creation = moneyWithoutId.Year_of_creation,
                    Country = moneyWithoutId.Country,
                    OwnerUserName = existingMoney.OwnerUserName
                };

                var result = await _moneyCollection.ReplaceOneAsync(
                    x => x.Id == id,
                    updatedMoney
                );
                await _cache.RemoveAsync("money_all");
                await _cache.RemoveAsync($"money_{id}");

                if (result.MatchedCount == 0)
                {

                    return NotFound();
                }


                var response = new Money_
                {
                    Name = updatedMoney.Name,
                    Year_of_creation = updatedMoney.Year_of_creation,
                    Country = updatedMoney.Country
                };

                return Ok(response);
            }
        }
        [Authorize]
        // DELETE api/money/{id}
        [HttpDelete("{id}")]
        public async Task<ActionResult> Delete(string id)
        {
            RequestsTotal.Inc();

            if (id.Length != 24)
            {
                ErrorsTotal.Inc();
                return NotFound("id состоит из 24 символов");
            }
            var existingMoney = await _moneyCollection.Find(x => x.Id == id).FirstOrDefaultAsync();

            if (existingMoney == null)
                return NotFound();

            var userId = User.FindFirst(ClaimTypes.Name)?.Value;

            if (existingMoney.OwnerUserName != userId)
                return Forbid();



            var client = _httpClientFactory.CreateClient("UserService");

            var request = new HttpRequestMessage(
                HttpMethod.Delete,
                "api/User/money");

            request.Content = JsonContent.Create(new
            {
                MoneyId = id
            });

          
            var authorization = Request.Headers.Authorization.ToString();

            if (!string.IsNullOrWhiteSpace(authorization))
            {
                request.Headers.TryAddWithoutValidation(
                    "Authorization",
                    authorization);
            }

            var response = await client.SendAsync(request);
            var responseBody = await response.Content.ReadAsStringAsync();

            Console.WriteLine(
                $"UserService DELETE status: {(int)response.StatusCode}");

            Console.WriteLine(
                $"UserService response: {responseBody}");

           
            if (!response.IsSuccessStatusCode)
            {
                ErrorsTotal.Inc();

                return StatusCode(
                    StatusCodes.Status502BadGateway,
                    $"Не удалось удалить монету из коллекции пользователя. " +
                    $"UserService: {(int)response.StatusCode}: {responseBody}");
            }


            var result = await _moneyCollection.DeleteOneAsync(x => x.Id == id);
            if (!response.IsSuccessStatusCode)
            {
                ErrorsTotal.Inc();



                return StatusCode(
                    StatusCodes.Status502BadGateway,
                    $"UserService вернул {(int)response.StatusCode}: {responseBody}");
            }

            await _cache.RemoveAsync("money_all");


            if (result.DeletedCount == 0)
            {
                ErrorsTotal.Inc();
                return NotFound();
            }



            await _cache.RemoveAsync($"money_{id}");
            await _cache.RemoveAsync("money_all");
            MoneyCount.Dec();
            return Ok();
        }

        // FILTER api/money/
        [HttpGet("filter")]
        public async Task<ActionResult<Money_>> Filter([FromQuery] int? year, [FromQuery] string comparison)
        {
            var query = _moneyCollection.AsQueryable();
            RequestsTotal.Inc();
            string cacheKey = $"money_filter_{comparison}_{year}";

            var cached = await _cache.GetStringAsync(cacheKey);
            if (cached != null)
            {
                var data = JsonSerializer.Deserialize<Money_>(cached);
                return Ok(data);
            }
            switch (comparison.ToLower())
            {
                case "больше":
                    query = query.Where(x => x.Year_of_creation > year.Value);
                    break;

                case "меньше":
                    query = query.Where(x => x.Year_of_creation < year.Value);
                    break;
                default:
                    {
                        ErrorsTotal.Inc();
                        return BadRequest("Значение сравнения разрешено использовать только 'больше' или 'меньше'");
                    }
            }

            var entities = await Task.Run(() => query.ToList());
            var result = entities.Select(m => new Money_
            {
                Name = m.Name,
                Year_of_creation = m.Year_of_creation,
                Country = m.Country
            });
            var options = new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5)
            };
            await _cache.SetStringAsync(cacheKey, JsonSerializer.Serialize(result), options);
            return Ok(result);
        }

        [Authorize]
        [HttpGet("get_by_list_of_ids")]
        public async Task<ActionResult<List<Money>>> GetByIds(
        [FromQuery] List<string>? ids,
         CancellationToken cancellationToken)
        {
            if (ids == null || ids.Count == 0)
                return Ok(new List<Money>());

            if (ids.Any(id =>
                string.IsNullOrWhiteSpace(id) ||
                !MongoDB.Bson.ObjectId.TryParse(id, out _)))
            {
                return BadRequest("Передан некорректный ID монеты.");
            }

            var money = await _moneyCollection
                .Find(m => ids.Contains(m.Id))
                .ToListAsync(cancellationToken);

            return Ok(money);
        }
    }
}

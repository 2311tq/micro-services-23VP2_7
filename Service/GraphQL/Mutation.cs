using Azure.Core;
using HotChocolate.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Distributed;
using MongoDB.Bson;
using MongoDB.Driver;
using Service.Models;
using System.Net.Http.Json;
using System.Security.Claims;


namespace WebAPIApp.GraphQL
{
    public class Mutation
    {
        private readonly IMongoCollection<Money> _moneyCollection;
        private readonly IDistributedCache _cache;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly IHttpClientFactory _httpClientFactory;

        public Mutation(
            IMongoCollection<Money> moneyCollection,
            IDistributedCache cache,
            IHttpContextAccessor httpContextAccessor,
            IHttpClientFactory httpClientFactory)
        {
            _moneyCollection = moneyCollection;
            _cache = cache;
            _httpContextAccessor = httpContextAccessor;
            _httpClientFactory = httpClientFactory;
        }

        [Authorize]
        public async Task<Money_> AddMoney(
            string Name,
            int Year_of_creation,
            string Country)
        {
            if (string.IsNullOrWhiteSpace(Name))
            {
                throw new GraphQLException("Введите название.");
            }

            if (Year_of_creation <= 0)
            {
                throw new GraphQLException(
                    "Неверно указан год создания.");
            }

            if (string.IsNullOrWhiteSpace(Country))
            {
                throw new GraphQLException("Укажите страну.");
            }


            var ownerUserName = _httpContextAccessor.HttpContext?
                .User
                .FindFirstValue(ClaimTypes.Name);

            if (string.IsNullOrWhiteSpace(ownerUserName))
            {
                throw new GraphQLException(
                    "Не удалось определить пользователя.");
            }


            var money = new Money
            {
                Name = Name,
                Year_of_creation = Year_of_creation,
                Country = Country,
                OwnerUserName = ownerUserName
            };


            await _moneyCollection.InsertOneAsync(money);


            var client = _httpClientFactory.CreateClient("UserService");

            var request = new HttpRequestMessage(
                HttpMethod.Post,
                "api/User/money");

            request.Content = JsonContent.Create(new
            {
                MoneyId = money.Id,
                OwnerUserName = ownerUserName
            });

            var authorization = _httpContextAccessor.HttpContext?
                .Request.Headers.Authorization.ToString();

            if (!string.IsNullOrWhiteSpace(authorization))
            {
                request.Headers.TryAddWithoutValidation(
                    "Authorization",
                    authorization);
            }

            var response = await client.SendAsync(request);

            var responseBody =
                await response.Content.ReadAsStringAsync();

            Console.WriteLine(
                $"UserService response: {(int)response.StatusCode}");
            Console.WriteLine(responseBody);


            if (!response.IsSuccessStatusCode)
            {
                await _moneyCollection.DeleteOneAsync(
                    x => x.Id == money.Id);

                throw new GraphQLException(
                    $"Не удалось добавить монету в коллекцию пользователя: {responseBody}");
            }

            await _cache.RemoveAsync("money_all");

            return new Money_
            {
                Name = money.Name,
                Year_of_creation = money.Year_of_creation,
                Country = money.Country
            };
        }
        [Authorize]
        public async Task<string> Delete(string id)
        {
            if (id.Length != 24)
            {
                throw new GraphQLException(
                    "Некорректный ID монеты.");
            }

            var httpContext = _httpContextAccessor.HttpContext;


            var existingMoney = await _moneyCollection
                .Find(x => x.Id == id)
                .FirstOrDefaultAsync();

            if (existingMoney == null)
            {
                throw new GraphQLException(
                    "Удаляемая монета не найдена.");
            }

          
            var userName = httpContext.User
                .FindFirstValue(ClaimTypes.Name);

            if (string.IsNullOrWhiteSpace(userName))
            {
                throw new GraphQLException(
                    "Не удалось определить пользователя из JWT.");
            }

            
            if (existingMoney.OwnerUserName != userName)
            {
                throw new GraphQLException(
                    "Нельзя удалять монету другого пользователя.");
            }

            
            var client = _httpClientFactory.CreateClient("UserService");

            using var request = new HttpRequestMessage(
                HttpMethod.Delete,
                "api/User/money");

            request.Content = JsonContent.Create(new
            {
                MoneyId = id
            });

            
            var authorization = httpContext.Request
                .Headers.Authorization.ToString();

            if (!string.IsNullOrWhiteSpace(authorization))
            {
                request.Headers.TryAddWithoutValidation(
                    "Authorization",
                    authorization);
            }

            using var response = await client.SendAsync(request);

            var responseBody =
                await response.Content.ReadAsStringAsync();

          
            if (!response.IsSuccessStatusCode)
            {
                throw new GraphQLException(
                   "Не удалось удалить монету");
            }

            
            var result = await _moneyCollection.DeleteOneAsync(
                x => x.Id == id);

            if (result.DeletedCount == 0)
            {
                throw new GraphQLException(
                    "Не удалось удалить монету");
            }


            await _cache.RemoveAsync($"money_{id}");
            await _cache.RemoveAsync("money_all");

            return "Монета успешно удалена";
        }
        [Authorize]
        public async Task<Money_> UpdateMoney(
    string id,
    string Name,
    int Year_of_creation,
    string Country)
        {

            if (id.Length != 24)
            {
                throw new GraphQLException(
                    "Некорректный ID монеты.");
            }


            if (string.IsNullOrWhiteSpace(Name))
            {
                throw new GraphQLException(
                    "Название монеты обязательно.");
            }

          
            if (Year_of_creation <= 0)
            {
                throw new GraphQLException(
                    "Неверно указан год создания.");
            }

          
            if (string.IsNullOrWhiteSpace(Country))
            {
                throw new GraphQLException(
                    "Укажите страну.");
            }

            
            var userName = _httpContextAccessor.HttpContext?
                .User
                .FindFirstValue(ClaimTypes.Name);

            if (string.IsNullOrWhiteSpace(userName))
            {
                throw new GraphQLException(
                    "Не удалось определить пользователя.");
            }

            
            var existingMoney = await _moneyCollection
                .Find(x => x.Id == id)
                .FirstOrDefaultAsync();

            if (existingMoney == null)
            {
                throw new GraphQLException(
                    "Монета не найдена.");
            }

           
            if (existingMoney.OwnerUserName != userName)
            {
                throw new GraphQLException(
                    "У вас отсутствуют права на изменение этой монеты.");
            }

            
            var updatedMoney = new Money
            {
                Id = id,
                Name = Name,
                Year_of_creation = Year_of_creation,
                Country = Country,
                OwnerUserName = existingMoney.OwnerUserName
            };

          
            var result = await _moneyCollection.ReplaceOneAsync(
                x => x.Id == id,
                updatedMoney);

            if (result.MatchedCount == 0)
            {
                throw new GraphQLException(
                    "Не удалось обновить монету.");
            }

            
            await _cache.RemoveAsync($"money_{id}");
            await _cache.RemoveAsync("money_all");

           
            return new Money_
            {
                Name = updatedMoney.Name,
                Year_of_creation = updatedMoney.Year_of_creation,
                Country = updatedMoney.Country
            };
        }
    }
}
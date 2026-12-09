using MongoDB.Bson;
using Service.Models;
using System.Net.Http.Json;

namespace WebAPIApp.GraphQL
{
    public sealed class DataLoader
        : BatchDataLoader<string, Money>
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IHttpContextAccessor _httpContextAccessor;

        public DataLoader(
            IHttpClientFactory httpClientFactory,
            IHttpContextAccessor httpContextAccessor,
            IBatchScheduler batchScheduler,
            DataLoaderOptions options)
            : base(batchScheduler, options)
        {
            _httpClientFactory = httpClientFactory;
            _httpContextAccessor = httpContextAccessor;
        }

        protected override async Task<IReadOnlyDictionary<string, Money>>
            LoadBatchAsync(
                IReadOnlyList<string> keys,
                CancellationToken cancellationToken)
        {
            var ids = keys
                .Where(id => ObjectId.TryParse(id, out _))
                .ToList();

            if (ids.Count == 0)
                return new Dictionary<string, Money>();

            var client =
                _httpClientFactory.CreateClient("MoneyService");

            var query = string.Join("&",
        ids.Select(id => $"ids={Uri.EscapeDataString(id)}"));

            using var request = new HttpRequestMessage(
                HttpMethod.Get,
                $"api/Money/get_by_list_of_ids?{query}");


            var authorization = _httpContextAccessor.HttpContext?
                .Request.Headers.Authorization.ToString();

          

            if (!string.IsNullOrWhiteSpace(authorization))
            {
                request.Headers.TryAddWithoutValidation(
                    "Authorization",
                    authorization);
            }

            using var response = await client.SendAsync(
                request,
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(
                    cancellationToken);

                throw new GraphQLException(
                    $"Ошибка:" +
                    $"{(int)response.StatusCode}: {body}");
            }

            var moneyList =
                await response.Content.ReadFromJsonAsync<List<Money>>(
                    cancellationToken: cancellationToken)
                ?? new List<Money>();

            return moneyList
                .Where(m => !string.IsNullOrWhiteSpace(m.Id))
                .GroupBy(m => m.Id)
                .ToDictionary(
                    group => group.Key,
                    group => group.First());
        }
    }
}

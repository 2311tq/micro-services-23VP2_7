using MongoDB.Driver;
using Service.Models;
using HotChocolate;


namespace WebAPIApp.GraphQL
{

    public class Query
    {
        public async Task<List<Money>> GetMoney(
              IMongoCollection<Money> moneyCollection)
        {
            return await moneyCollection
                .Find(_ => true)
                .ToListAsync();
        }

        public async Task<Money?> GetMoneyById(
            IMongoCollection<Money> moneyCollection,string MoneyID)
        {
            return await moneyCollection
                    .Find(x => x.Id == MoneyID)
                    .FirstOrDefaultAsync();

        }
        public async Task<List<Money>> FilterMoney(
    int? year,
    string comparison,
    [Service] IMongoCollection<Money> moneyCollection)
        {
            if (!year.HasValue)
            {
                throw new GraphQLException("Укажите год создания.");
            }

            if (string.IsNullOrWhiteSpace(comparison))
            {
                throw new GraphQLException(
                    "Укажите сравнение: больше или меньше.");
            }

            var filterBuilder = Builders<Money>.Filter;

            FilterDefinition<Money> filter =
                comparison.Trim().ToLowerInvariant() switch
                {
                    "больше" => filterBuilder.Gt(
                        x => x.Year_of_creation, year.Value),

                    "меньше" => filterBuilder.Lt(
                        x => x.Year_of_creation, year.Value),

                    _ => throw new GraphQLException(
                        "Разрешено использовать только «больше» или «меньше».")
                };

            return await moneyCollection
                .Find(filter)
                .ToListAsync();
        }
    }
}
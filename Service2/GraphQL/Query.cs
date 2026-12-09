using GraphQL.DataLoader;
using GreenDonut;
using HotChocolate;
using MongoDB.Bson;
using MongoDB.Driver;
using Service.Models;
using System.Text.Json;
using static Service2.GraphQL.GraphQL;

namespace WebAPIApp.GraphQL
{
   

    public class Query
    {
       
        public async Task<List<User>> GetUser(
              IMongoCollection<User> userCollection)
        {
            return await userCollection
                .Find(_ => true)
                .ToListAsync();
        }

        public async Task<UserGraphQL?> GetUserById(
     string userId,
     [Service] IMongoCollection<User> userCollection,
     DataLoader moneyDataLoader,
     CancellationToken cancellationToken)
        {
            var user = await userCollection
                .Find(x => x.Id == userId)
                .FirstOrDefaultAsync(cancellationToken);

            if (user == null)
                return null;

            var moneyIds = (user.Money_Collection ?? new List<string>())
                .Where(id => ObjectId.TryParse(id, out _))
                .ToList();

            var moneyTasks = moneyIds.Select(id =>
                moneyDataLoader.LoadAsync(id, cancellationToken));

            var loadedMoney = await Task.WhenAll(moneyTasks);

            return new UserGraphQL
            {
                Id = user.Id,
                Name = user.Name,
                UserName = user.Username,
                EMail = user.EMail,
                Country = user.Country,
                MoneyCollection = loadedMoney
                    .Where(money => money != null)
                    .ToList()
            };
        }


    }
}


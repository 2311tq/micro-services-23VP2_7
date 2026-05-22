using MongoDB.Driver;

namespace Service.Models
{
    public class MongoDBService
    {
        private readonly IMongoCollection<User> _moneyCollection;

        public MongoDBService()
        {
            var mongoClient = new MongoClient("mongodb://localhost:27017");

            var mongoDatabase = mongoClient.GetDatabase("Numismatic_Club");

            _moneyCollection = mongoDatabase.GetCollection<User>("Users");
        }

        public async Task<List<User>> GetAsync() =>
            await _moneyCollection.Find(_ => true).ToListAsync();

        public async Task CreateAsync(User newMoney) =>
            await _moneyCollection.InsertOneAsync(newMoney);
    }
}

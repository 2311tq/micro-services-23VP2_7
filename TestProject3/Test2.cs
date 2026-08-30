using Microsoft.VisualStudio.TestTools.UnitTesting;
using MongoDB.Bson;
using MongoDB.Driver;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace TestProject3
{
    [TestClass]
    public class UserApiTests
    {
        private HttpClient _httpClient;
        private List<string> _moneyIds;
        private Random _rnd;

        [TestInitialize]
        public void Setup()
        {
            _httpClient = new HttpClient();
            _httpClient.BaseAddress = new Uri("http://localhost:5048");

            _rnd = new Random();

            var client = new MongoClient("mongodb://localhost:27017");
            var db = client.GetDatabase("Numismatic_Club");
            var collection = db.GetCollection<BsonDocument>("Money");

            _moneyIds = collection
                .Find(_ => true)
                .ToList()
                .Select(x => x["_id"].ToString())
                .ToList();
        }

        private List<string> GetRandomMoneyIds()
        {
            int count = _rnd.Next(1, Math.Min(5, _moneyIds.Count));

            return _moneyIds
                .OrderBy(_ => _rnd.Next())
                .Take(count)
                .ToList();
        }

        private async Task<int> RunUsers(int count)
        {
            int success = 0;

            for (int i = 0; i < count; i++)
            {
                var user = new
                {
                    Name = $"User_{i}",
                    EMail = $"user{i}_{Guid.NewGuid():N}@mail.com",
                    Country = "Russia",
                    Money_Collection = GetRandomMoneyIds()
                };

                var json = JsonSerializer.Serialize(user);
                var content = new StringContent(json, Encoding.UTF8, "application/json");

                var response = await _httpClient.PostAsync("api/user", content);

                if (response.IsSuccessStatusCode)
                    success++;
            }

            return success;
        }

        [TestMethod]
        public async Task Add100Users()
        {
            var success = await RunUsers(100);
            Assert.AreEqual(100, success);
        }

        [TestMethod]
        public async Task Add1000Users()
        {
            var success = await RunUsers(1000);
            Assert.AreEqual(1000, success);
        }
        [TestMethod]
        public async Task DeleteAllUsers()
        {
            while (true)
            {
                var getResponse = await _httpClient.GetAsync("api/user");

                Assert.IsTrue(getResponse.IsSuccessStatusCode, "GET /api/user failed");

                var content = await getResponse.Content.ReadAsStringAsync();

                if (string.IsNullOrWhiteSpace(content))
                    break;

                using JsonDocument doc = JsonDocument.Parse(content);

                if (doc.RootElement.ValueKind != JsonValueKind.Array)
                    Assert.Fail("Response is not an array");

                if (doc.RootElement.GetArrayLength() == 0)
                    break;

                var ids = new List<string>();

                foreach (var element in doc.RootElement.EnumerateArray())
                {
                  
                    if (element.TryGetProperty("id", out var idProp) ||
                        element.TryGetProperty("Id", out idProp))
                    {
                        var id = idProp.GetString();
                        if (!string.IsNullOrEmpty(id))
                            ids.Add(id);
                    }
                }

                foreach (var id in ids)
                {
                    var deleteResponse = await _httpClient.DeleteAsync($"api/user/{id}");

                    Assert.IsTrue(deleteResponse.IsSuccessStatusCode,
                        $"Failed to delete user {id}");
                }

                await Task.Delay(200);
            }

            var final = await _httpClient.GetAsync("api/user");

            Assert.IsTrue(final.IsSuccessStatusCode);

            var finalContent = await final.Content.ReadAsStringAsync();

            using JsonDocument finalDoc = JsonDocument.Parse(finalContent);

            Assert.AreEqual(0, finalDoc.RootElement.GetArrayLength());
        }
    }
}
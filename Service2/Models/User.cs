
using MongoDB.Driver;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;
using System.Text.Json.Serialization;
namespace Service.Models
{
    public class User
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]

        [JsonIgnore]
        public string Id { get; set; }
        public string Name { get; set; }
        public List <string> Money_Collection { get; set; }
        public string EMail { get; set; } 
        public string Country { get; set; }
        public int RegisteredObjects { get; set; } = 0;
        public string Username { get; set; }
        public string Password { get; set; }

        public string OwnerId { get; set; }

      

    }
}

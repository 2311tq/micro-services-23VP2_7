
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
        [BsonIgnoreIfDefault]
        [JsonIgnore]
        public string Id { get; set; }
        public string Name { get; set; }
        public List <string> Money_Collection { get; set; }
        public string EMail { get; set; } 
        public string Country { get; set; }
        public int RegisteredObjects { get; set; } = 0;

    }
}

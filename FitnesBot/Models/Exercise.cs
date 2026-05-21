using System.Text.Json.Serialization;

namespace FitnesBot.Models
{ 
    public class Exercise
    {
        [JsonPropertyName("userId")]
        public long UserId { get; set; }

        [JsonPropertyName("dayOfWeek")]
        public string DayOfWeek { get; set; }

        [JsonPropertyName("id")]
        public string Id { get; set; }

        [JsonPropertyName("name")]
        public string Name { get; set; }

        [JsonPropertyName("bodyPart")]
        public string BodyPart { get; set; }

        [JsonPropertyName("equipment")]
        public string Equipment { get; set; }

        [JsonPropertyName("target")]
        public string Target { get; set; }

        [JsonPropertyName("instructions")]
        public string[] Instructions { get; set; }
    }
}
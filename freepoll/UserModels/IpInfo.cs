using System.Text.Json.Serialization;

namespace freepoll.UserModels
{
    public class IpInfo
    {
        [JsonPropertyName("ip")]
        public string Ip { get; set; }

        [JsonPropertyName("hostname")]
        public string Hostname { get; set; }

        [JsonPropertyName("city")]
        public string City { get; set; }

        [JsonPropertyName("region")]
        public string Region { get; set; }

        [JsonPropertyName("country")]
        public string Country { get; set; }

        [JsonPropertyName("loc")]
        public string Loc { get; set; }

        [JsonPropertyName("org")]
        public string Org { get; set; }

        [JsonPropertyName("postal")]
        public string Postal { get; set; }
    }

    public class IPLocation
    {
        public string IP { get; set; }
        public string Region { get; set; }
    }
}
using Elastic.Clients.Elasticsearch;
using Microsoft.Extensions.Configuration;

namespace TBS.DataAccess.Elastic;

public class ElasticClientFactory
{
    private readonly ElasticsearchClient _client;

    public ElasticClientFactory(IConfiguration config)
    {
        var url      = config["Elasticsearch:Url"] ?? "http://localhost:9200";
        var settings = new ElasticsearchClientSettings(new Uri(url))
            // Tell the client to use the Id property as the document _id for BookDocument.
            .DefaultMappingFor<BookDocument>(m => m.IdProperty(d => d.Id))
            .RequestTimeout(TimeSpan.FromSeconds(30));
        _client = new ElasticsearchClient(settings);
    }

    public ElasticsearchClient GetClient() => _client;
}

using System.Collections.Generic;
using System.IO;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using Syncfusion.EJ2.SpellChecker;

var builder = WebApplication.CreateBuilder(args);
var configuration = builder.Configuration;

var licenseKey = configuration["SYNCFUSION_LICENSE_KEY"];
if (!string.IsNullOrEmpty(licenseKey))
{
    Syncfusion.Licensing.SyncfusionLicenseProvider.RegisterLicense(licenseKey);
}

var dictionaryPath = configuration["SPELLCHECK_DICTIONARY_PATH"];
dictionaryPath = Path.Combine(builder.Environment.ContentRootPath, string.IsNullOrEmpty(dictionaryPath) ? "Data/dict" : dictionaryPath);
var dictionaryJson = configuration["SPELLCHECK_JSON_FILENAME"];
dictionaryJson = Path.Combine(dictionaryPath, string.IsNullOrEmpty(dictionaryJson) ? "spellcheck.json" : dictionaryJson);
if (!int.TryParse(configuration["SPELLCHECK_CACHE_COUNT"], out var cacheCount))
{
    cacheCount = 1;
}

if (File.Exists(dictionaryJson))
{
    var dictionaries = new List<DictionaryData>();
    var personalDictionary = string.Empty;
    foreach (var entry in JsonConvert.DeserializeObject<List<DictionaryData>>(File.ReadAllText(dictionaryJson)) ?? [])
    {
        dictionaries.Add(new DictionaryData(entry.LanguadeID, Path.Combine(dictionaryPath, entry.DictionaryPath), Path.Combine(dictionaryPath, entry.AffixPath)));
        personalDictionary = Path.Combine(dictionaryPath, entry.PersonalDictPath);
    }

    SpellChecker.InitializeDictionaries(dictionaries, personalDictionary, cacheCount);
}

// Pascal case, as the Syncfusion editor expects.
builder.Services.AddControllers().AddNewtonsoftJson(options => options.SerializerSettings.ContractResolver = new DefaultContractResolver());
builder.Services.AddMemoryCache();
// The editor calls Import from the app's pages, which on some installs are on another host name. Import and Export
// work only on what the request carries, and nothing is sent with credentials.
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader()));
builder.Services.Configure<GzipCompressionProviderOptions>(options => options.Level = System.IO.Compression.CompressionLevel.Optimal);
builder.Services.AddResponseCompression();

var app = builder.Build();

app.UseCors();
app.UseResponseCompression();
app.MapControllers();
app.MapGet("/health", () => "ok");

app.Run();

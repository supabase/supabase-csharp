using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Supabase.AspNetCore.Authentication;
using Supabase.Extensions.DependencyInjection;

const string url = "http://127.0.0.1:54321";
const string key = "publishable-key";

var client = new Supabase.Client(url, key);
using var provider = new ServiceCollection().AddSupabase(url, key).BuildServiceProvider();
var resolved = provider.GetRequiredService<Supabase.Client>();

var api = new ServiceCollection().AddLogging();
api.AddAuthentication().AddSupabaseJwtBearer(options =>
{
    options.Url = url;
    options.PublishableKey = key;
});
using var apiProvider = api.BuildServiceProvider();
var jwtBearer = apiProvider.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>().Get(JwtBearerDefaults.AuthenticationScheme);

Console.WriteLine($"Supabase {client.GetType().Assembly.GetName().Version}, resolved from DI: {resolved is not null}, Supabase JWT bearer authority: {jwtBearer.Authority}");

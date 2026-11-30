using Microsoft.Extensions.DependencyInjection;
using Supabase.Extensions.DependencyInjection;

const string url = "http://127.0.0.1:54321";
const string key = "publishable-key";

var client = new Supabase.Client(url, key);
using var provider = new ServiceCollection().AddSupabase(url, key).BuildServiceProvider();
var resolved = provider.GetRequiredService<Supabase.Client>();

Console.WriteLine($"Supabase {client.GetType().Assembly.GetName().Version}, resolved from DI: {resolved is not null}");

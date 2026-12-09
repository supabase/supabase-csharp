using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;
using Supabase.Postgrest.Exceptions;
using Supabase.Postgrest.Interfaces;
using Supabase.Postgrest.Models;
using Supabase.Postgrest.Responses;

namespace Supabase.Postgrest.Requests;

/// <summary>
/// A read that answers from the cache first, then from the server. Returned by
/// <see cref="IPostgrestTableWithCache{T}.Get"/>; it raises <see cref="PropertyChanged"/> as its properties change.
/// </summary>
/// <typeparam name="TModel">The model the rows are read into.</typeparam>
public class CacheBackedRequest<TModel> : INotifyPropertyChanged where TModel : BaseModel, new()
{
    /// <summary>
    /// Handles <see cref="RemoteModelsPopulated"/>.
    /// </summary>
    /// <param name="sender">The request whose server response arrived.</param>
    public delegate void RemoteModelsPopulatedEventHandler(CacheBackedRequest<TModel> sender);

    /// <summary>
    /// The Async action that represents the Remote Request
    /// </summary>
    private readonly Func<Task<ModeledResponse<TModel>>> remoteRequestAction;

    /// <summary>
    /// The Postgrest Table Instance
    /// </summary>
    private readonly IPostgrestTableWithCache<TModel> instance;

    /// <summary>
    /// The Cache lookup key - a Base64 encoded reproducible URL for this request configuration.
    /// </summary>
    private string CacheKey { get; }

    /// <summary>
    /// The Caching provider.
    /// </summary>
    private readonly IPostgrestCacheProvider cacheProvider;

    private List<TModel> models = new List<TModel>();
    private ModeledResponse<TModel>? response;
    private bool wasCacheHit;
    private DateTime? cacheTime;
    private bool wasResponseCached;

    /// <summary>
    /// The rows read from the cache, or an empty list when the cache held none. The rows from the server are in
    /// <see cref="Response"/>.
    /// </summary>
    public List<TModel> Models
    {
        get => this.models;
        set => this.SetField(ref this.models, value);
    }

    /// <summary>
    /// The response from the server, or null until the background request completes.
    /// </summary>
    public ModeledResponse<TModel>? Response
    {
        get => this.response;
        protected set => this.SetField(ref this.response, value);
    }

    /// <summary>
    /// Whether the cache held rows for this request.
    /// </summary>
    public bool WasCacheHit
    {
        get => this.wasCacheHit;
        protected set => this.SetField(ref this.wasCacheHit, value);
    }

    /// <summary>
    /// Whether the response from the server was stored in the cache.
    /// </summary>
    public bool WasResponseCached
    {
        get => this.wasResponseCached;
        protected set => this.SetField(ref this.wasResponseCached, value);
    }

    /// <summary>
    /// When the cached rows were stored, in UTC, or null when nothing was cached.
    /// </summary>
    public DateTime? CacheTime
    {
        get => this.cacheTime;
        protected set => this.SetField(ref this.cacheTime, value);
    }

    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>
    /// Raised when the response from the server has been cached and set on <see cref="Response"/>.
    /// </summary>
    public event RemoteModelsPopulatedEventHandler? RemoteModelsPopulated;

    /// <summary>
    /// Creates a request for the query <paramref name="instance"/> holds, cached under a key built from its URL.
    /// Nothing is loaded until the table starts the request; <see cref="IPostgrestTableWithCache{T}.Get"/> does that.
    /// </summary>
    /// <param name="instance">The table whose pending query is read.</param>
    /// <param name="cacheProvider">Stores and returns the cached rows.</param>
    /// <param name="remoteRequestAction">Sends the read to the server.</param>
    public CacheBackedRequest(IPostgrestTableWithCache<TModel> instance, IPostgrestCacheProvider cacheProvider,
        Func<Task<ModeledResponse<TModel>>> remoteRequestAction)
    {
        this.instance = instance;
        this.cacheProvider = cacheProvider;
        this.remoteRequestAction = remoteRequestAction;

        this.CacheKey = Convert.ToBase64String(Encoding.UTF8.GetBytes(this.instance.GenerateUrl()));
    }

    /// <summary>
    /// Attempts to load a model from the cache. 
    /// </summary>
    internal async Task TryLoadFromCacheAsync()
    {
        try
        {
            var cachedModel = await this.cacheProvider.GetItem<CachedModel<TModel>?>(this.CacheKey).ConfigureAwait(false);

            if (cachedModel == null) return;

            Debugger.Instance.Log(this, $"Loaded cached model from key: {this.CacheKey}");

            this.WasCacheHit = true;
            this.CacheTime = cachedModel.CachedAt;
            this.Models = cachedModel.Models ?? new List<TModel>();
        }
        catch (Exception ex)
        {
            Debugger.Instance.Log(this, ex.Message);
        }
    }

    /// <summary>
    /// Loads the remote models in the background. Nothing awaits this, so a failure is logged instead of thrown.
    /// </summary>
    internal async Task InvokeAsync()
    {
        try
        {
            await this.LoadRemoteAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Debugger.Instance.Log(this, ex.Message, ex as PostgrestException);
        }
    }

    /// <summary>
    /// Invokes the stored <see cref="remoteRequestAction"/>
    /// </summary>
    private async Task LoadRemoteAsync()
    {
        var result = await this.remoteRequestAction.Invoke().ConfigureAwait(false);
        await this.Cache(result).ConfigureAwait(false);

        RemoteModelsPopulated?.Invoke(this);
    }

    /// <summary>
    /// Caches a modeled response using the <see cref="cacheProvider"/>
    /// </summary>
    /// <param name="response"></param>
    private async Task Cache(ModeledResponse<TModel> response)
    {
        var cacheTime = DateTime.UtcNow;
        var modelToBeCached = new CachedModel<TModel>
        {
            Models = response.Models,
            CachedAt = cacheTime
        };

        await this.cacheProvider.SetItem(this.CacheKey, modelToBeCached).ConfigureAwait(false);

        this.Response = response;
        this.CacheTime = cacheTime;
        this.WasResponseCached = true;
    }

    /// <summary>
    /// Raises a property change event.
    /// </summary>
    /// <param name="propertyName"></param>
    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    /// <summary>
    /// Sets a field within this instance and raises <see cref="OnPropertyChanged"/>
    /// </summary>
    /// <param name="field"></param>
    /// <param name="value"></param>
    /// <param name="propertyName"></param>
    /// <typeparam name="T"></typeparam>
    /// <returns></returns>
    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        this.OnPropertyChanged(propertyName);
        return true;
    }
}
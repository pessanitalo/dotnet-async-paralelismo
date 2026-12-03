using System.Threading.Channels;
using Microsoft.EntityFrameworkCore;
using Pedidos.Api.Data;
using Pedidos.Api.Interfaces;
using Pedidos.Api.Repositories;
using Pedidos.Api.Workers;

var builder = WebApplication.CreateBuilder(args);

// Pedido <-> Cliente/Itens/Pagamento se referenciam; ignorar ciclos evita erro no JSON.
builder.Services.AddControllers()
    .AddJsonOptions(o =>
    {
        o.JsonSerializerOptions.ReferenceHandler = System.Text.Json.Serialization.ReferenceHandler.IgnoreCycles;
        o.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
    });
builder.Services.AddOpenApi();

builder.Services.AddDbContext<AppDbContext>(opt =>
    opt.UseNpgsql(builder.Configuration.GetConnectionString("Pedidos")));

builder.Services.AddScoped<IClienteRepository, ClienteRepository>();
builder.Services.AddScoped<IPedidoRepository, PedidoRepository>();

builder.Services.AddHttpClient<ICatalogoClient, CatalogoClient>(client =>
{
    var cfg = builder.Configuration.GetSection("Catalogo");
    client.BaseAddress = new Uri(cfg["BaseUrl"] ?? throw new InvalidOperationException("Catalogo:BaseUrl não configurado."));
    client.Timeout = TimeSpan.FromSeconds(cfg.GetValue("TimeoutSegundos", 5));
});

// Fila de pagamentos: limitada (bounded) para que a produção não ultrapasse o consumo sem controle.
builder.Services.AddSingleton<Channel<int>>(Channel.CreateBounded<int>(
    new BoundedChannelOptions(builder.Configuration.GetValue("Pagamento:CapacidadeFila", 100))
    {
        FullMode = BoundedChannelFullMode.Wait
    }));
builder.Services.AddHostedService<PagamentoWorker>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    // Seed só em Development e só se a tabela estiver vazia
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await Seed.ExecutarAsync(db);
}

app.UseAuthorization();
app.MapControllers();

app.Run();

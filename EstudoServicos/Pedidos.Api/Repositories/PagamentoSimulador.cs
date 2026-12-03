namespace Pedidos.Api.Repositories;

// Simula um gateway de pagamento: demora de 200 a 1500 ms e aprova cerca de 80%.
public static class PagamentoSimulador
{
    public static async Task<(bool Aprovado, string? Motivo)> ProcessarAsync(CancellationToken ct)
    {
        await Task.Delay(Random.Shared.Next(200, 1501), ct);

        return Random.Shared.NextDouble() < 0.8
            ? (true, null)
            : (false, "Pagamento recusado pela operadora (simulação).");
    }
}

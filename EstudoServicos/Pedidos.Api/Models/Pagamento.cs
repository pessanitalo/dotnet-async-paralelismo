namespace Pedidos.Api.Models;

public class Pagamento
{
    public int Id { get; set; }
    public int PedidoId { get; set; }             // relação 1:1 com Pedido
    public decimal Valor { get; set; }
    public MetodoPagamento Metodo { get; set; }
    public StatusPagamento Status { get; set; } = StatusPagamento.Pendente;
    public string? MotivoRecusa { get; set; }
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
    public DateTime? ProcessadoEm { get; set; }

    public Pedido? Pedido { get; set; }
}

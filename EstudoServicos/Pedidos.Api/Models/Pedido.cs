namespace Pedidos.Api.Models;

public class Pedido
{
    public int Id { get; set; }
    public int ClienteId { get; set; }
    public StatusPedido Status { get; set; } = StatusPedido.Pendente;
    public decimal Total { get; set; }
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;

    public Cliente? Cliente { get; set; }
    public List<ItemPedido> Itens { get; set; } = [];
    public Pagamento? Pagamento { get; set; }
}

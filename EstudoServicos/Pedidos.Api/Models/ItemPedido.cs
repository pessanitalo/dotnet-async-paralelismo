namespace Pedidos.Api.Models;

public class ItemPedido
{
    public int Id { get; set; }
    public int PedidoId { get; set; }
    public int ProdutoId { get; set; }            // referência lógica ao Catálogo, sem FK
    public string NomeProduto { get; set; } = string.Empty;   // foto do nome no momento da compra
    public int Quantidade { get; set; }
    public decimal PrecoUnitario { get; set; }    // foto do preço no momento da compra

    public Pedido? Pedido { get; set; }
}

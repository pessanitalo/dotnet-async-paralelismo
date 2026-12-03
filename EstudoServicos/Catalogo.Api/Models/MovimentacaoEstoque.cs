namespace Catalogo.Api.Models;

public class MovimentacaoEstoque
{
    public long Id { get; set; }
    public int ProdutoId { get; set; }
    public TipoMovimentacao Tipo { get; set; }
    public int Quantidade { get; set; }          // sempre positiva; o Tipo indica o sentido
    public int? PedidoId { get; set; }           // referência lógica ao Pedidos, sem FK
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;

    public Produto? Produto { get; set; }
}

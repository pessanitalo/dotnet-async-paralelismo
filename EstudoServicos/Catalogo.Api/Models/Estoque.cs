namespace Catalogo.Api.Models;

public class Estoque
{
    public int ProdutoId { get; set; }          // PK e FK (relação 1:1 com Produto)
    public int Quantidade { get; set; }
    public DateTime AtualizadoEm { get; set; } = DateTime.UtcNow;

    // Token de concorrência otimista (xmin do PostgreSQL), usado na etapa de reserva
    public uint Versao { get; set; }

    public Produto? Produto { get; set; }
}

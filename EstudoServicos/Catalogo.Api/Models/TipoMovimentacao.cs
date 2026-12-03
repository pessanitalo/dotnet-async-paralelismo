namespace Catalogo.Api.Models;

public enum TipoMovimentacao
{
    Entrada = 1,   // reposição de estoque
    Reserva = 2,   // baixa por pedido
    Estorno = 3    // devolução por pedido cancelado
}

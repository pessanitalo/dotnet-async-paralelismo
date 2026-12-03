namespace Pedidos.Api.Models;

public enum StatusPedido
{
    Pendente = 1,
    Pago = 2,
    Cancelado = 3
}

public enum StatusPagamento
{
    Pendente = 1,
    Aprovado = 2,
    Recusado = 3
}

public enum MetodoPagamento
{
    Pix = 1,
    Cartao = 2,
    Boleto = 3
}

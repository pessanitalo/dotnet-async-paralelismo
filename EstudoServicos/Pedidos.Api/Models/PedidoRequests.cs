namespace Pedidos.Api.Models;

public record ItemPedidoRequest(int ProdutoId, int Quantidade);

// Preço e nome NÃO vêm do cliente da API: são lidos do Catálogo.
public record CriarPedidoRequest(int ClienteId, MetodoPagamento Metodo, List<ItemPedidoRequest> Itens);

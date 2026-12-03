using Microsoft.AspNetCore.Mvc;
using Pedidos.Api.Interfaces;
using Pedidos.Api.Models;

namespace Pedidos.Api.Controllers;

// Endpoint de diagnóstico da etapa 5: mostra a chamada Pedidos -> Catálogo funcionando
// e como a falha do outro serviço vira uma resposta HTTP clara.
[ApiController]
[Route("api/catalogo")]
public class CatalogoController(ICatalogoClient catalogo) : ControllerBase
{
    [HttpGet("produtos/{id:int}")]
    public async Task<ActionResult<ProdutoCatalogo>> ObterProduto(int id, CancellationToken ct)
    {
        try
        {
            var produto = await catalogo.ObterProdutoAsync(id, ct);
            return produto is null ? NotFound() : produto;
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            return StatusCode(StatusCodes.Status504GatewayTimeout, "Timeout ao consultar o Catálogo.");
        }
        catch (HttpRequestException ex)
        {
            return StatusCode(StatusCodes.Status502BadGateway, $"Catálogo indisponível: {ex.Message}");
        }
    }
}

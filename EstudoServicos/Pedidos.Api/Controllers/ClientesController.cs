using Microsoft.AspNetCore.Mvc;
using Pedidos.Api.Interfaces;
using Pedidos.Api.Models;

namespace Pedidos.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ClientesController(IClienteRepository clientes) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<Cliente>>> Listar(CancellationToken ct) =>
        await clientes.ListarAsync(ct);

    [HttpGet("{id:int}")]
    public async Task<ActionResult<Cliente>> ObterPorId(int id, CancellationToken ct)
    {
        var cliente = await clientes.ObterPorIdAsync(id, ct);
        return cliente is null ? NotFound() : cliente;
    }
}

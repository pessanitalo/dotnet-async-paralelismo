using Catalogo.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace Catalogo.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Produto> Produtos => Set<Produto>();
    public DbSet<Estoque> Estoques => Set<Estoque>();
    public DbSet<MovimentacaoEstoque> Movimentacoes => Set<MovimentacaoEstoque>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("catalogo");

        modelBuilder.Entity<Produto>(e =>
        {
            e.ToTable("produtos");
            e.Property(p => p.Nome).HasMaxLength(200).IsRequired();
            e.Property(p => p.Descricao).HasMaxLength(1000);
            e.Property(p => p.Categoria).HasMaxLength(100).IsRequired();
            e.Property(p => p.Preco).HasPrecision(12, 2);
            e.HasIndex(p => p.Categoria);
            e.HasOne(p => p.Estoque)
             .WithOne(s => s.Produto)
             .HasForeignKey<Estoque>(s => s.ProdutoId);
        });

        modelBuilder.Entity<Estoque>(e =>
        {
            e.ToTable("estoques");
            e.HasKey(s => s.ProdutoId);
            // Mapeia a coluna de sistema xmin do PostgreSQL como token de concorrência
            e.Property(s => s.Versao).IsRowVersion();
            e.ToTable(t => t.HasCheckConstraint("ck_estoques_quantidade", "\"Quantidade\" >= 0"));
        });

        modelBuilder.Entity<MovimentacaoEstoque>(e =>
        {
            e.ToTable("movimentacoes_estoque");
            e.Property(m => m.Tipo).HasConversion<string>().HasMaxLength(20);
            e.HasIndex(m => m.ProdutoId);
            e.HasIndex(m => m.PedidoId);
            e.HasOne(m => m.Produto).WithMany().HasForeignKey(m => m.ProdutoId);
        });
    }
}

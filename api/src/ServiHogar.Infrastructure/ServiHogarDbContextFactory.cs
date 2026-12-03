using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ServiHogar.Infrastructure;

public class ServiHogarDbContextFactory : IDesignTimeDbContextFactory<ServiHogarDbContext>
{
    public ServiHogarDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<ServiHogarDbContext>();
        optionsBuilder.UseSqlite("Data Source=App_Data/servihogar.db");
        return new ServiHogarDbContext(optionsBuilder.Options);
    }
}
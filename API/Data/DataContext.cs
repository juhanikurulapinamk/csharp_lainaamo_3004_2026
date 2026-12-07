
using API.Models;
using Microsoft.EntityFrameworkCore;

namespace API.Data;

public class DataContext(DbContextOptions options) : DbContext(options)
{
    // Propertyn nimestä tulee tietokantataulun nimi.
    // Tässä siis Categories.
    public DbSet<Category> Categories { get; set; }
    public DbSet<Item> Items { get; set; }

    
    // DataContext.cs
    public DbSet<ItemCopy> ItemCopies { get; set; }

    
    public DbSet<AppUser> Users { get; set; }

    
    public DbSet<Tag> Tags { get; set; }
    
    
    // DataContext.cs
    public DbSet<Loan> Loans { get; set; }

    
    // DataContext.cs
    public DbSet<Fine> Fines { get; set; }

    
    // DataContext.cs
    public DbSet<Reservation> Reservations { get; set; }

    
// DataContext.cs
    public DbSet<LogEntry> LogEntries { get; set; }


    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Ignore jättää modelin pois tietokannasta (ja migraatioista).
        // Pelkkä DbSetin poistaminen ei riitä, koska EF löytää modelin myös
        // muiden modelien navigaatiopropertyjen kautta.
        //
        // Esimerkki: poista kommentti alta, niin LogEntries-taulu ei tule
        // seuraavaan migraatioon (dotnet ef migrations add ...)
        
        //modelBuilder.Ignore<Item>();
        //modelBuilder.Ignore<ItemCopy>();
        //modelBuilder.Ignore<AppUser>();
        //modelBuilder.Ignore<Tag>();
        //modelBuilder.Ignore<Loan>();
        //modelBuilder.Ignore<Fine>();
        //modelBuilder.Ignore<Reservation>();
        //modelBuilder.Ignore<LogEntry>();
        
    
    }

}
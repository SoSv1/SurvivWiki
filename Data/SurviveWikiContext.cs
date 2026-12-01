using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using SurviveWiki.Models;

namespace SurviveWiki.Data;

public class SurviveWikiContext : IdentityDbContext<IdentityUser>
{
    public SurviveWikiContext(DbContextOptions<SurviveWikiContext> options) : base(options) { }

    public DbSet<Item> Items => Set<Item>();
    public DbSet<RecipeIngredient> RecipeIngredients => Set<RecipeIngredient>();
    public DbSet<GuideStep> GuideSteps => Set<GuideStep>();
    public DbSet<PageRevision> PageRevisions => Set<PageRevision>();
    public DbSet<Bookmark> Bookmarks => Set<Bookmark>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Configure the Recipe many-to-many relationship
        modelBuilder.Entity<RecipeIngredient>()
            .HasOne(ri => ri.ResultItem)
            .WithMany(i => i.CraftedFrom)
            .HasForeignKey(ri => ri.ResultItemId);

        modelBuilder.Entity<RecipeIngredient>()
            .HasOne(ri => ri.IngredientItem)
            .WithMany(i => i.UsedIn)
            .HasForeignKey(ri => ri.IngredientItemId);

        modelBuilder.Entity<PageRevision>()
            .HasOne(revision => revision.Item)
            .WithMany()
            .HasForeignKey(revision => revision.ItemId);

        modelBuilder.Entity<PageRevision>()
            .HasIndex(revision => new { revision.ItemId, revision.Status });

        modelBuilder.Entity<PageRevision>()
            .HasIndex(revision => revision.AuthorId);

        // A player saves a page once; the same item twice is one bookmark.
        modelBuilder.Entity<Bookmark>()
            .HasIndex(bookmark => new { bookmark.UserId, bookmark.ItemId })
            .IsUnique();

        modelBuilder.Entity<Bookmark>()
            .HasOne(bookmark => bookmark.Item)
            .WithMany()
            .HasForeignKey(bookmark => bookmark.ItemId);
    }
}
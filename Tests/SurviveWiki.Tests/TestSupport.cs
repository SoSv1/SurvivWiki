using Microsoft.AspNetCore.Hosting;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using SurviveWiki.Data;

namespace SurviveWiki.Tests;

/// <summary>Points the services at the real project folder, so they read the real data files.</summary>
internal sealed class ProjectEnvironment : IWebHostEnvironment
{
    public ProjectEnvironment()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "SurviveWiki.csproj")))
        {
            folder = folder.Parent;
        }

        ContentRootPath = folder?.FullName ?? throw new DirectoryNotFoundException("Could not find SurviveWiki.csproj above the test folder.");
        WebRootPath = Path.Combine(ContentRootPath, "wwwroot");
        ContentRootFileProvider = new PhysicalFileProvider(ContentRootPath);
        WebRootFileProvider = new PhysicalFileProvider(WebRootPath);
    }

    public string ApplicationName { get; set; } = "SurviveWiki";
    public string EnvironmentName { get; set; } = "Testing";
    public string ContentRootPath { get; set; }
    public string WebRootPath { get; set; }
    public IFileProvider ContentRootFileProvider { get; set; }
    public IFileProvider WebRootFileProvider { get; set; }
}

/// <summary>A fresh SQLite database in memory for one test, with the real schema.</summary>
internal sealed class TestDatabase : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");

    public TestDatabase()
    {
        _connection.Open();
        using var context = NewContext();
        context.Database.EnsureCreated();
    }

    public SurviveWikiContext NewContext() =>
        new(new DbContextOptionsBuilder<SurviveWikiContext>().UseSqlite(_connection).Options);

    public void Dispose() => _connection.Dispose();
}

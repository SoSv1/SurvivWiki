using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using SurviveWiki.Data;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorPages();
builder.Services.AddIdentity<IdentityUser, IdentityRole>(options =>
    {
        options.User.RequireUniqueEmail = true;
    })
    .AddEntityFrameworkStores<SurviveWikiContext>()
    .AddDefaultTokenProviders();
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
});
builder.Services.AddSingleton<SurviveWiki.Services.ItemImages>();
builder.Services.AddSingleton<SurviveWiki.Services.SearchTopics>();
builder.Services.AddSingleton<SurviveWiki.Services.ItemNotes>();
builder.Services.AddScoped<SurviveWiki.Services.PageRevisionService>();
builder.Services.AddSingleton<SurviveWiki.Services.CreatureGuide>();
builder.Services.AddDbContext<SurviveWikiContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection") 
    ?? "Data Source=survivewiki.db"));

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    var context = services.GetRequiredService<SurviveWikiContext>();
    
    // Call our static Initialize method
    DbInitializer.Initialize(context, app.Environment.ContentRootPath);

    // Give the Moderator role to the accounts listed in configuration (see Data/ModeratorRoles.cs).
    await ModeratorRoles.SyncAsync(
        services.GetRequiredService<RoleManager<IdentityRole>>(),
        services.GetRequiredService<UserManager<IdentityUser>>(),
        app.Configuration,
        services.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(ModeratorRoles)));
}
// ... rest of the file
// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

// Any 404 (a mistyped address or an item with no page) shows a page that offers a search.
app.UseStatusCodePagesWithReExecute("/NotFound");

app.UseHttpsRedirection();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();
app.MapRazorPages()
   .WithStaticAssets();

app.Run();

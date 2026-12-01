using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ModularSlices.Modularity;
using ModularSlices.Modularity.Persistence;
using ModularSlices.Modules.Catalog;
using ModularSlices.Modules.Orders;
using ModularSlices.ServiceDefaults;

var builder = Host.CreateApplicationBuilder(args);
builder.AddServiceDefaults();
builder.AddModule<CatalogModule>();
builder.AddModule<OrdersModule>();

using var host = builder.Build();
var stopping = host.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping;

foreach (var module in host.Services.GetServices<ModuleContext>())
{
    using var scope = host.Services.CreateScope();
    var db = (DbContext)scope.ServiceProvider.GetRequiredService(module.ContextType);
    await db.Database.MigrateAsync(stopping);
}

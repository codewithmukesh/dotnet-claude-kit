using ModularSlices.Modularity;
using ModularSlices.Modularity.Events;
using ModularSlices.Modules.Catalog;
using ModularSlices.Modules.Orders;
using ModularSlices.ServiceDefaults;

var builder = Host.CreateApplicationBuilder(args);
builder.AddServiceDefaults();
builder.AddModule<CatalogModule>();
builder.AddModule<OrdersModule>();
builder.Services.AddOutboxWorker();

await builder.Build().RunAsync();

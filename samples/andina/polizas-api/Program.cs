var app = WebApplication.CreateBuilder(args).Build();

app.MapGet("/polizas/{id}", (int id) => Results.Ok(new { id }));
app.MapPost("/polizas", () => Results.Created());

app.Run();

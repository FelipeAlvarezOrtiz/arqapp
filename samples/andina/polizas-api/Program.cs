var b = WebApplication.CreateBuilder(args);
b.Services.AddScoped<Tarificador>();
var app = b.Build();

app.MapGet("/polizas/{id}", (int id) => TypedResults.Ok(new PolizaResponse(id, "11111111-1", 0m)));
app.MapPost("/polizas", (EmitirPolizaRequest req, Tarificador t) =>
    TypedResults.Created($"/polizas/1", new PolizaResponse(1, req.Rut, t.Prima(new CalculoPrima(req.Plan, 1)))));

app.Run();

public record EmitirPolizaRequest(string Rut, string Plan);
public record PolizaResponse(int Id, string Rut, decimal Prima);

/// Interno: solo lo usa el tarificador, no sale en la firma de ningún endpoint.
public record CalculoPrima(string Plan, int Factor);

public class Tarificador
{
    public decimal Prima(CalculoPrima c) => c.Factor * 10m;
}

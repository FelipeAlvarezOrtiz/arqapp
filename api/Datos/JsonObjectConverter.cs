using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace ArqApp.Datos;

/// props/layout/antes/despues: JsonObject en C#, jsonb en PostgreSQL.
public sealed class JsonObjectConverter() : ValueConverter<JsonObject, string>(
    v => v.ToJsonString(null),
    v => JsonNode.Parse(v, null, default)!.AsObject());

public sealed class JsonObjectComparer() : ValueComparer<JsonObject>(
    (a, b) => JsonNode.DeepEquals(a, b),
    v => v.ToJsonString(null).GetHashCode(),
    v => JsonNode.Parse(v.ToJsonString(null), null, default)!.AsObject());

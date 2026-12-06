using System.Text.RegularExpressions;
using Patrol.Core.Configuration;

namespace Patrol.Core.Clients;

/// <summary>
/// Client registration by the administrator (RF-06, RF-08, RF-09). Clients are never deleted: a client that is
/// deactivated keeps its history and is left out of the following schedules.
/// </summary>
public sealed class ClientService(IClientRepository clients, ICatalogRepository catalog)
{
    public const int MaxRoundsPerWeek = 7;

    public const int MaxCodeLength = 20;

    public static readonly Error NotFound = new("clients.not_found", "El cliente no existe.");
    public static readonly Error MissingCompany = new(
        "clients.no_company", "Faltan los datos de la empresa (límites de coordenadas). Configúrelos antes de registrar clientes.");
    public static readonly Error InvalidZone = new("clients.zone", "Seleccione una zona activa.");
    public static readonly Error InvalidPropertyType = new("clients.property_type", "Seleccione un tipo de inmueble activo.");
    public static readonly Error InvalidRisk = new("clients.risk", "El nivel de riesgo debe estar entre 1 y 5.");
    public static readonly Error InvalidRounds = new(
        "clients.rounds", $"Las rondas por semana deben estar entre 0 y {MaxRoundsPerWeek}.");
    public static readonly Error MissingText = new("clients.text", "El nombre y la dirección son obligatorios.");
    public static readonly Error InvalidCode = new(
        "clients.code", "El código admite hasta 20 caracteres: letras, números y guion.");
    public static readonly Error CodeTaken = new("clients.code_taken", "Ya existe un cliente con ese código.");

    public Task<IReadOnlyList<ClientListItem>> ListAsync(ClientFilter filter) => clients.GetAllAsync(filter);

    public Task<ClientDetails?> GetAsync(int id) => clients.GetByIdAsync(id);

    public async Task<Result<int>> CreateAsync(ClientData client)
    {
        var validation = await ValidateAsync(client, null);
        if (validation.Error is not null)
        {
            return Result<int>.Failure(validation.Error);
        }

        return Result<int>.Success(await clients.CreateAsync(validation.Clean!));
    }

    public async Task<Result> UpdateAsync(int id, ClientData client)
    {
        if (await clients.GetByIdAsync(id) is null)
        {
            return Result.Failure(NotFound);
        }

        var validation = await ValidateAsync(client, id);
        if (validation.Error is not null)
        {
            return Result.Failure(validation.Error);
        }

        await clients.UpdateAsync(id, validation.Clean!);
        return Result.Success();
    }

    private async Task<(Error? Error, ClientData? Clean)> ValidateAsync(ClientData client, int? currentId)
    {
        // The code is the company's own identifier of the client: stored in capitals and unique, even among
        // inactive clients, so duplicates are caught when the client list is loaded.
        var code = (client.Code ?? string.Empty).Trim().ToUpperInvariant();
        if (!CodePattern.IsMatch(code))
        {
            return (InvalidCode, null);
        }

        var owner = await clients.GetIdByCodeAsync(code);
        if (owner is not null && owner != currentId)
        {
            return (CodeTaken, null);
        }

        if (string.IsNullOrWhiteSpace(client.Name) || string.IsNullOrWhiteSpace(client.Address))
        {
            return (MissingText, null);
        }

        if (client.RiskLevel is < 1 or > 5)
        {
            return (InvalidRisk, null);
        }

        if (client.ContractedRoundsPerWeek is < 0 or > MaxRoundsPerWeek)
        {
            return (InvalidRounds, null);
        }

        var zones = await catalog.GetZonesAsync();
        if (!zones.Any(z => z.Id == client.ZoneId && z.IsActive))
        {
            return (InvalidZone, null);
        }

        var types = await catalog.GetPropertyTypesAsync();
        if (!types.Any(t => t.Id == client.PropertyTypeId && t.IsActive))
        {
            return (InvalidPropertyType, null);
        }

        // The coordinates must fall inside the operating area of the company, which catches swapped or mistyped values.
        var company = await catalog.GetCompanySettingsAsync();
        if (company is null)
        {
            return (MissingCompany, null);
        }

        if (client.Latitude < company.MinLatitude || client.Latitude > company.MaxLatitude
            || client.Longitude < company.MinLongitude || client.Longitude > company.MaxLongitude)
        {
            return (new Error(
                "clients.coordinates",
                $"Las coordenadas están fuera del área de la empresa: latitud entre {company.MinLatitude} y {company.MaxLatitude}, " +
                $"longitud entre {company.MinLongitude} y {company.MaxLongitude}."), null);
        }

        return (null, client with
        {
            Code = code,
            Name = client.Name.Trim(),
            Address = client.Address.Trim(),
            ContactName = Clean(client.ContactName),
            Phone = Clean(client.Phone),
        });
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static readonly Regex CodePattern = new("^[A-Z0-9-]{1,20}$", RegexOptions.Compiled);
}

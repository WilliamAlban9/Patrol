using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Patrol.Core.Clients;

namespace Patrol.Web.Pages.Admin.Clients;

/// <summary>
/// Client form shared by the create and edit pages. Coordinates are entered as text and read with a dot or a
/// comma as decimal separator, so the form does not depend on the regional settings of the server or browser.
/// </summary>
public sealed class ClientInput
{
    [Required(ErrorMessage = "Ingrese el código del cliente.")]
    [RegularExpression(@"^\s*[A-Za-z0-9-]{1,20}\s*$", ErrorMessage = "Hasta 20 caracteres: letras, números y guion.")]
    public string Code { get; set; } = string.Empty;

    [Range(1, int.MaxValue, ErrorMessage = "Seleccione la zona.")]
    public int ZoneId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Seleccione el tipo de inmueble.")]
    public int PropertyTypeId { get; set; }

    [Required(ErrorMessage = "Ingrese el nombre.")]
    [StringLength(150, ErrorMessage = "Máximo 150 caracteres.")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Ingrese la dirección.")]
    [StringLength(300, ErrorMessage = "Máximo 300 caracteres.")]
    public string Address { get; set; } = string.Empty;

    [StringLength(150, ErrorMessage = "Máximo 150 caracteres.")]
    public string? ContactName { get; set; }

    [StringLength(20, ErrorMessage = "Máximo 20 caracteres.")]
    public string? Phone { get; set; }

    [Required(ErrorMessage = "Ingrese la latitud.")]
    [RegularExpression(Coordinate, ErrorMessage = "Latitud no válida (ejemplo: -0.123456).")]
    public string Latitude { get; set; } = string.Empty;

    [Required(ErrorMessage = "Ingrese la longitud.")]
    [RegularExpression(Coordinate, ErrorMessage = "Longitud no válida (ejemplo: -78.456789).")]
    public string Longitude { get; set; } = string.Empty;

    [Range(1, 5, ErrorMessage = "Seleccione un nivel de riesgo entre 1 y 5.")]
    public int RiskLevel { get; set; } = 3;

    [Range(0, ClientService.MaxRoundsPerWeek, ErrorMessage = "Entre 0 y 7 rondas por semana.")]
    public int ContractedRoundsPerWeek { get; set; } = 3;

    public bool IsActive { get; set; } = true;

    private const string Coordinate = @"^\s*-?\d{1,3}([.,]\d{1,6})?\s*$";

    public ClientData ToData() => new(
        Code, ZoneId, PropertyTypeId, Name, Address, ContactName, Phone,
        Parse(Latitude), Parse(Longitude), RiskLevel, ContractedRoundsPerWeek, IsActive);

    public static ClientInput From(ClientDetails client) => new()
    {
        Code = client.Code,
        ZoneId = client.ZoneId,
        PropertyTypeId = client.PropertyTypeId,
        Name = client.Name,
        Address = client.Address,
        ContactName = client.ContactName,
        Phone = client.Phone,
        Latitude = client.Latitude.ToString("0.000000", CultureInfo.InvariantCulture),
        Longitude = client.Longitude.ToString("0.000000", CultureInfo.InvariantCulture),
        RiskLevel = client.RiskLevel,
        ContractedRoundsPerWeek = client.ContractedRoundsPerWeek,
        IsActive = client.IsActive,
    };

    private static decimal Parse(string value) =>
        decimal.Parse(value.Trim().Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture);
}

namespace AddisEats.Api.Models;

using System.ComponentModel.DataAnnotations;
using AddisEats.Api.Validation;

/// <summary>
/// Query filter and pagination parameters for listing Addis Ababa restaurants.
/// </summary>
public class RestaurantQuery
{
    private const int MaxPage = 1000;
    private const int MaxLimit = 50;
    private int _page = 1;
    private int _limit = 20;

    /// <summary>
    /// Single Addis Ababa neighborhood filter (case-insensitive).
    /// </summary>
    /// <example>Bole</example>
    [StringLength(100, ErrorMessage = "Area filter cannot exceed 100 characters.")]
    public string? Area { get; set; }

    /// <summary>
    /// Multiple Addis Ababa neighborhood filters (case-insensitive, up to 10 areas).
    /// </summary>
    /// <example>["Bole", "Kazanchis"]</example>
    [MaxLength(10, ErrorMessage = "At most 10 areas can be specified.")]
    public List<string>? Areas { get; set; }

    /// <summary>
    /// Maximum acceptable delivery fee in Ethiopian Birr (ETB).
    /// </summary>
    /// <example>60.00</example>
    [EtbAmount(ErrorMessage = "Maximum delivery fee must be a positive ETB amount with at most two decimal places.")]
    public decimal? MaxFeeEtb { get; set; }

    /// <summary>
    /// 1-based page number to retrieve (clamped between 1 and 1000).
    /// </summary>
    /// <example>1</example>
    [Range(1, MaxPage, ErrorMessage = "Page must be between 1 and 1000.")]
    public int Page
    {
        get => _page;
        set => _page = value > MaxPage ? MaxPage : (value < 1 ? 1 : value);
    }

    /// <summary>
    /// Maximum number of restaurants per page (1 to 50).
    /// </summary>
    /// <example>10</example>
    [Range(1, MaxLimit, ErrorMessage = "Limit must be between 1 and 50.")]
    public int Limit
    {
        get => _limit;
        set => _limit = value > MaxLimit ? MaxLimit : (value < 1 ? 1 : value);
    }
}

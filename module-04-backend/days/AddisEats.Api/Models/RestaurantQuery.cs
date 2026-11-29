namespace AddisEats.Api.Models;

using System.ComponentModel.DataAnnotations;

public class RestaurantQuery
{
    private const int MaxLimit = 50;
    private const int MaxPage = 1000;
    private int _limit = 10;
    private int _page = 1;

    public string? Area { get; set; }

    [MaxLength(10, ErrorMessage = "At most 10 areas can be specified.")]
    public List<string>? Areas { get; set; }

    public string? Name { get; set; }
    public decimal? MaxFeeEtb { get; set; }

    public int Page
    {
        get => _page;
        set => _page = value > MaxPage ? MaxPage : (value < 1 ? 1 : value);
    }

    public int Limit
    {
        get => _limit;
        set => _limit = value > MaxLimit ? MaxLimit : (value < 1 ? 1 : value);
    }
}

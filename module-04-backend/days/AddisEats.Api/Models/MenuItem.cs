namespace AddisEats.Api.Models;

using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using AddisEats.Api.Validation;

public class MenuItem
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public decimal Price { get; set; }
    [JsonIgnore]
    public StoredFileMetadata? Photo { get; set; }
}

public class CreateMenuItemRequest
{
    [Required(ErrorMessage = "Menu item name is required.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Menu item name must be between 2 and 100 characters.")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Category is required.")]
    [StringLength(50, MinimumLength = 2, ErrorMessage = "Category must be between 2 and 50 characters.")]
    public string Category { get; set; } = string.Empty;

    [Required(ErrorMessage = "Price is required.")]
    [EtbAmount(ErrorMessage = "Price must be positive with at most two decimal places.")]
    public decimal Price { get; set; }
}

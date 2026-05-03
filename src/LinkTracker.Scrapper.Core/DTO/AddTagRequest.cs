using System.ComponentModel.DataAnnotations;

namespace LinkTracker.Scrapper.Core.DTO;

public record AddTagRequest
{
    [Required(ErrorMessage = "Имя тега обязательно")]
    [StringLength(100, MinimumLength = 1, ErrorMessage = "Имя тега должно быть от 1 до 100 символов")]
    public string Name { get; init; } = string.Empty;
}

using System.ComponentModel.DataAnnotations;

namespace LinkTracker.Scrapper.Core.DTO;

public record UpdateTagRequest
{
    [Required(ErrorMessage = "Старое имя тега обязательно")]
    public string OldName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Новое имя тега обязательно")]
    [StringLength(100, MinimumLength = 1, ErrorMessage = "Имя тега должно быть от 1 до 100 символов")]
    public string NewName { get; set; } = string.Empty;
}

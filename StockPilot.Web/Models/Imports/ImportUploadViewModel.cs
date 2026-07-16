using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using StockPilot.Application.Imports.Dtos;

namespace StockPilot.Web.Models.Imports;

public class ImportUploadViewModel
{
    [Required(ErrorMessage = "Excel dosyasi secimi zorunludur.")]
    public IFormFile? File { get; set; }

    public ExcelImportOptionsDto Options { get; set; } = new();
}

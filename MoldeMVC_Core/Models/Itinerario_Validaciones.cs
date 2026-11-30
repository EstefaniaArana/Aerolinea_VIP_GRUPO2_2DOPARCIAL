using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace MoldeMVC_Core.Models
{
    [ModelMetadataType(typeof(ItinerarioMetadata))]
    public partial class Itinerario
    {
    }

    public class ItinerarioMetadata
    {
        [Required(ErrorMessage = "La referencia es obligatoria.")]
        [RegularExpression("^IT-[0-9A-Z-]{4,20}$", ErrorMessage = "Formato: IT-20261108.")]
        [Display(Name = "Referencia")]
        public string Referencia { get; set; } = "";

        [Required(ErrorMessage = "El nombre es obligatorio.")]
        [StringLength(150, MinimumLength = 5)]
        [Display(Name = "Nombre")]
        public string Nombre { get; set; } = "";

        [Required]
        [Display(Name = "Estado")]
        public string Estado { get; set; } = "";
    }
}

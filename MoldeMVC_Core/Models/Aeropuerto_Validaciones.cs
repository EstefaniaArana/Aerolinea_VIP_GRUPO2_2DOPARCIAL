using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace MoldeMVC_Core.Models
{
    // Clase parcial: conecta la entidad con su clase de metadatos (Data Annotations)
    [ModelMetadataType(typeof(AeropuertoMetadata))]
    public partial class Aeropuerto
    {
    }

    public class AeropuertoMetadata
    {
        [Required(ErrorMessage = "El código IATA es obligatorio.")]
        [RegularExpression("^[A-Z]{3}$", ErrorMessage = "El código IATA son 3 letras mayúsculas (ej. UIO).")]
        [Display(Name = "Código IATA")]
        public string CodigoIATA { get; set; } = "";

        [Required(ErrorMessage = "El nombre es obligatorio.")]
        [StringLength(120, MinimumLength = 3)]
        [Display(Name = "Nombre")]
        public string Nombre { get; set; } = "";

        [Required(ErrorMessage = "La localidad es obligatoria.")]
        [StringLength(80, MinimumLength = 2)]
        [Display(Name = "Localidad")]
        public string Localidad { get; set; } = "";

        [Display(Name = "Activo")]
        public bool Activo { get; set; }
    }
}

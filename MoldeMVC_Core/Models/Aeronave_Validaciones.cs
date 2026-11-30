using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace MoldeMVC_Core.Models
{
    [ModelMetadataType(typeof(AeronaveMetadata))]
    public partial class Aeronave : IValidatableObject
    {
        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            // RT-01: la flota es de Phenom 300E con máximo 7 asientos
            if (Modelo.CapacidadAsientos < 1 || Modelo.CapacidadAsientos > CapacidadMaxima)
                yield return new ValidationResult("La capacidad debe estar entre 1 y " + CapacidadMaxima + " asientos.", new[] { "Modelo.CapacidadAsientos" });

            if (Estado != "DISPONIBLE" && Estado != "NO_DISPONIBLE")
                yield return new ValidationResult("Estado no válido.", new[] { "Estado" });
        }
    }

    public class AeronaveMetadata
    {
        [Required(ErrorMessage = "La matrícula es obligatoria.")]
        [RegularExpression("^[A-Z]{2}-[0-9]{2,4}$", ErrorMessage = "Formato de matrícula: AV-01.")]
        [Display(Name = "Matrícula")]
        public string Matricula { get; set; } = "";

        [Required]
        [Display(Name = "Estado operativo")]
        public string Estado { get; set; } = "";
    }
}

using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace MoldeMVC_Core.Models
{
    [ModelMetadataType(typeof(RutaMetadata))]
    public partial class Ruta : IValidatableObject
    {
        // Validaciones que comparan varios campos (se ejecutan en el servidor)
        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (!string.IsNullOrEmpty(Origen.AeropuertoId) && Origen.AeropuertoId == Destino.AeropuertoId)
                yield return new ValidationResult("El origen y el destino deben ser distintos.", new[] { "Destino.AeropuertoId" });

            foreach (var f in Frecuencias)
            {
                if (f.DiaSemana < 1 || f.DiaSemana > 7)
                    yield return new ValidationResult("El día de la frecuencia debe estar entre 1 (lunes) y 7 (domingo).");
                else if (!TimeSpan.TryParse(f.HoraSalida, out var s) || !TimeSpan.TryParse(f.HoraLlegada, out var l))
                    yield return new ValidationResult("Las horas de la frecuencia deben tener formato HH:mm.");
                else if (l <= s)
                    yield return new ValidationResult("La hora de llegada debe ser posterior a la de salida (" + Dias[f.DiaSemana] + ").");
            }
        }
    }

    public class RutaMetadata
    {
        [Required]
        [Display(Name = "Origen")]
        public AeropuertoResumen Origen { get; set; } = new();

        [Required]
        [Display(Name = "Destino")]
        public AeropuertoResumen Destino { get; set; } = new();

        [Required(ErrorMessage = "La tarifa es obligatoria.")]
        [Range(1, 10000, ErrorMessage = "La tarifa debe estar entre 1 y 10000.")]
        [DataType(DataType.Currency)]
        [Display(Name = "Tarifa referencial (USD)")]
        public decimal TarifaReferencial { get; set; }

        [Display(Name = "Activa")]
        public bool Activa { get; set; }
    }
}

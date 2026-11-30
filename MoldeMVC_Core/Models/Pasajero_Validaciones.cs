using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace MoldeMVC_Core.Models
{
    // RF-024 / CP-014: datos obligatorios del pasajero (validados en cliente y servidor)
    [ModelMetadataType(typeof(PasajeroMetadata))]
    public partial class Pasajero : IValidatableObject
    {
        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            string numero = NumeroDocumento ?? "";

            if (TipoDocumento.Codigo == "CEDULA" && !CedulaValida(numero))
                yield return new ValidationResult("La cédula ecuatoriana no es válida (10 dígitos con dígito verificador).", new[] { nameof(NumeroDocumento) });

            if (TipoDocumento.Codigo == "PASAPORTE" && !System.Text.RegularExpressions.Regex.IsMatch(numero, "^[A-Za-z0-9]{5,20}$"))
                yield return new ValidationResult("El pasaporte debe tener entre 5 y 20 letras o números.", new[] { nameof(NumeroDocumento) });

            if (TipoDocumento.Codigo != "CEDULA" && TipoDocumento.Codigo != "PASAPORTE")
                yield return new ValidationResult("Seleccione un tipo de documento válido.", new[] { "TipoDocumento.Codigo" });

            if (FechaNacimiento != null && FechaNacimiento.Value.Date > DateTime.Today)
                yield return new ValidationResult("La fecha de nacimiento no puede ser futura.", new[] { nameof(FechaNacimiento) });

            if (FechaNacimiento != null && FechaNacimiento.Value.Year < 1900)
                yield return new ValidationResult("La fecha de nacimiento no es válida.", new[] { nameof(FechaNacimiento) });
        }
    }

    public class PasajeroMetadata
    {
        [Required(ErrorMessage = "El número de documento es obligatorio.")]
        [StringLength(20, MinimumLength = 5, ErrorMessage = "El documento debe tener entre 5 y 20 caracteres.")]
        [Display(Name = "Número de documento")]
        public string NumeroDocumento { get; set; } = "";

        [Required(ErrorMessage = "Los nombres son obligatorios.")]
        [StringLength(80, MinimumLength = 2)]
        [RegularExpression(@"^[A-Za-zÁÉÍÓÚáéíóúÑñÜü' ]+$", ErrorMessage = "Los nombres solo admiten letras.")]
        [Display(Name = "Nombres")]
        public string Nombres { get; set; } = "";

        [Required(ErrorMessage = "Los apellidos son obligatorios.")]
        [StringLength(80, MinimumLength = 2)]
        [RegularExpression(@"^[A-Za-zÁÉÍÓÚáéíóúÑñÜü' ]+$", ErrorMessage = "Los apellidos solo admiten letras.")]
        [Display(Name = "Apellidos")]
        public string Apellidos { get; set; } = "";

        [DataType(DataType.Date)]
        [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}", ApplyFormatInEditMode = true)]
        [Display(Name = "Fecha de nacimiento")]
        public DateTime? FechaNacimiento { get; set; }

        [EmailAddress(ErrorMessage = "Correo no válido.")]
        [DataType(DataType.EmailAddress)]
        [Display(Name = "Correo")]
        public string? Correo { get; set; }

        [RegularExpression(@"^\+?[0-9 ]{7,15}$", ErrorMessage = "Teléfono no válido (7 a 15 dígitos).")]
        [DataType(DataType.PhoneNumber)]
        [Display(Name = "Teléfono")]
        public string? Telefono { get; set; }

        [DataType(DataType.DateTime)]
        [Display(Name = "Fecha de registro")]
        public DateTime FechaRegistro { get; set; }
    }
}

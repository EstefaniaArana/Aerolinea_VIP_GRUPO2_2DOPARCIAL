using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace MoldeMVC_Core.Models
{
    [ModelMetadataType(typeof(ReservaMetadata))]
    public partial class Reserva
    {
    }

    public class ReservaMetadata
    {
        [Display(Name = "Código de reserva")]
        public string? CodigoReserva { get; set; }

        [DataType(DataType.DateTime)]
        [Display(Name = "Fecha de creación")]
        public DateTime FechaCreacion { get; set; }

        [DataType(DataType.DateTime)]
        [Display(Name = "Vence")]
        public DateTime? FechaExpiracion { get; set; }

        [Display(Name = "Estado")]
        public string Estado { get; set; } = "";
    }
}

// Scripts generales de Aerolínea VIP
$(function () {
    // Pago (pantalla 11): muestra solo números en la tarjeta y evita doble envío
    $("#numeroTarjeta").on("input", function () { this.value = this.value.replace(/[^0-9 ]/g, ""); });
    $("form.un-envio").on("submit", function () {
        $(this).find("button[type=submit]").prop("disabled", true).text("Procesando...");
    });

    // Confirmación antes de acciones con consecuencias (cancelar, eliminar)
    $("[data-confirmar]").on("click", function (e) {
        if (!confirm($(this).data("confirmar"))) e.preventDefault();
    });
});

// Pantalla 11: pago simulado.
// 1) La marca elegida define cuántos dígitos tiene la tarjeta y el código de seguridad.
// 2) Al pulsar "Pagar" se valida en el navegador y se abre la alerta (modal) de confirmación.
// 3) Solo al confirmar se envía el formulario. El servidor valida todo otra vez (RF-051).
$(function () {
    var $form = $("#formPago");
    if ($form.length === 0) return;

    var $numero = $("#numeroTarjeta"), $titular = $("#nombreTitular"), $venc = $("#vencimiento"), $cvv = $("#cvv");
    var modal = new bootstrap.Modal(document.getElementById("modalPago"));

    function marca() { return $("input[name=marcaTarjeta]:checked"); }
    function soloDigitos(t) { return (t || "").replace(/\D/g, ""); }

    // Ajusta el campo según la marca (Amex 15/4, Diners 14/3, Visa y Mastercard 16/3)
    function aplicarMarca() {
        var $m = marca();
        if ($m.length === 0) return;
        var largo = parseInt($m.data("longitud"), 10);
        var cvv = parseInt($m.data("cvv"), 10);
        $numero.attr("maxlength", largo + Math.floor((largo - 1) / 4));
        $numero.attr("placeholder", "0".repeat(largo).replace(/(.{4})/g, "$1 ").trim());
        $cvv.attr("maxlength", cvv).attr("placeholder", "•".repeat(cvv));
    }
    $("input[name=marcaTarjeta]").on("change", aplicarMarca);
    aplicarMarca();

    // Número en grupos de 4 y vencimiento con "/"
    $numero.on("input", function () { this.value = soloDigitos(this.value).replace(/(.{4})/g, "$1 ").trim(); });
    $venc.on("input", function () {
        var d = soloDigitos(this.value).substring(0, 4);
        this.value = d.length > 2 ? d.substring(0, 2) + "/" + d.substring(2) : d;
    });
    $cvv.on("input", function () { this.value = soloDigitos(this.value); });

    function validar() {
        var errores = [];
        var $m = marca();
        var numero = soloDigitos($numero.val());
        if ($("input[name=metodoPago]:checked").length === 0) errores.push("Seleccione el método de pago.");
        if ($m.length === 0) errores.push("Seleccione la marca de la tarjeta.");
        else {
            if (numero.length !== parseInt($m.data("longitud"), 10)) errores.push("La tarjeta " + $m.data("texto") + " debe tener " + $m.data("longitud") + " dígitos.");
            if ($cvv.val().length !== parseInt($m.data("cvv"), 10)) errores.push("El código de seguridad debe tener " + $m.data("cvv") + " dígitos.");
        }
        if ($.trim($titular.val()).length < 3) errores.push("Ingrese el nombre del titular.");
        var v = /^(\d{2})\/(\d{2})$/.exec($venc.val());
        if (!v || +v[1] < 1 || +v[1] > 12) errores.push("Vencimiento no válido (MM/AA).");
        else {
            var hoy = new Date();
            var fin = new Date(2000 + +v[2], +v[1], 1);   // primer día del mes siguiente
            if (fin <= hoy) errores.push("La tarjeta está caducada.");
        }
        return errores;
    }

    // Botón Pagar: valida y muestra la alerta de confirmación
    $("#btnPagar").on("click", function () {
        var errores = validar();
        if (errores.length > 0) {
            $("#erroresPago").html(errores.join("<br>")).show();
            $("html, body").animate({ scrollTop: 0 }, 200);
            return;
        }
        $("#erroresPago").hide();
        var numero = soloDigitos($numero.val());
        $("#confMetodo").text($("input[name=metodoPago]:checked").data("texto"));
        $("#confTarjeta").text(marca().data("texto") + " **** " + numero.slice(-4));
        modal.show();
    });

    // Confirmar en la alerta: envía una sola vez
    $("#btnConfirmarPago").on("click", function () {
        $(this).prop("disabled", true).text("Procesando...");
        $form.trigger("submit");
    });
});

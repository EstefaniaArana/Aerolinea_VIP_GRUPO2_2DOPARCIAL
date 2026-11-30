// Búsqueda de vuelos (pantallas 1 y 5): destinos dependientes del origen + validación del cliente.
// El servidor vuelve a validar todo (RF-051).
$(function () {
    var $form = $("#formBusqueda");
    if ($form.length === 0) return;

    var $origen = $("#origen"), $destino = $("#destino"), $fecha = $("#fecha"), $pasajeros = $("#pasajeros");
    var url = $form.data("destinos-url");
    var destinoInicial = $form.data("destino-inicial");

    // Carga los destinos que tienen ruta (directa o con escala) desde el origen elegido
    function cargarDestinos() {
        $destino.empty().append('<option value="">Seleccionar destino</option>');
        if (!$origen.val()) return;
        $.getJSON(url, { origen: $origen.val() }, function (lista) {
            $.each(lista, function (i, d) {
                $destino.append($("<option>").val(d.codigo).text(d.texto));
            });
            if (destinoInicial) { $destino.val(destinoInicial); destinoInicial = ""; }
        });
    }

    $origen.on("change", cargarDestinos);
    cargarDestinos();

    $form.on("submit", function (e) {
        var errores = [];
        if (!$origen.val() || !$destino.val()) errores.push("Seleccione el origen y el destino.");
        if (!$fecha.val()) errores.push("Indique la fecha de salida.");
        else if ($fecha.val() < $form.data("hoy")) errores.push("La fecha no puede ser anterior a hoy.");
        var n = parseInt($pasajeros.val(), 10);
        if (isNaN(n) || n < 1 || n > 7) errores.push("La cantidad de pasajeros debe estar entre 1 y 7.");

        if (errores.length > 0) {
            e.preventDefault();
            $("#errores").html(errores.join("<br>")).show();
        }
    });

    $("#btnLimpiar").on("click", function () {
        $fecha.val(""); $pasajeros.val(1); $destino.val(""); $("#errores").hide();
    });
});

// Pantalla 8: selección de asientos.
// Clic en un asiento verde -> azul (elegido). No deja elegir más asientos que pasajeros.
// El servidor vuelve a verificar la disponibilidad al continuar (RF-014 / RF-051).
$(function () {
    $(".grupo-asientos").each(function () {
        var $grupo = $(this);
        var maximo = parseInt($grupo.data("cantidad"), 10);

        function actualizar() {
            var elegidos = $grupo.find("input[name=asientos]:checked").length;
            $grupo.find(".contador").text(elegidos + " de " + maximo + " seleccionados");
            $grupo.find("input[name=asientos]").each(function () {
                $(this).closest(".asiento").toggleClass("asiento-elegido", this.checked);
            });
        }

        $grupo.find("input[name=asientos]").on("change", function () {
            var elegidos = $grupo.find("input[name=asientos]:checked").length;
            if (this.checked && elegidos > maximo) {
                // Si ya completó, el nuevo clic reemplaza al primer asiento elegido
                $grupo.find("input[name=asientos]:checked").not(this).first().prop("checked", false);
            }
            actualizar();
        });
        actualizar();
    });

    $("#formAsientos").on("submit", function (e) {
        var faltan = [];
        $(".grupo-asientos").each(function () {
            var $g = $(this);
            if ($g.find("input[name=asientos]:checked").length !== parseInt($g.data("cantidad"), 10))
                faltan.push($.trim($g.find(".card-header strong").text()));
        });
        if (faltan.length > 0) {
            e.preventDefault();
            $("#erroresAsientos").html("Complete la selección de asientos en: " + faltan.join(", ")).show();
        }
    });
});

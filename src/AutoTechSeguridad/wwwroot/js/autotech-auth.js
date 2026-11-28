(function () {
    "use strict";

    document.addEventListener("DOMContentLoaded", function () {
        // 1. Toggle accesible para mostrar/ocultar contraseñas sin bloquear pegar (WCAG 2.2 AA)
        const toggleButtons = document.querySelectorAll("[data-password-toggle]");
        toggleButtons.forEach(function (button) {
            button.addEventListener("click", function () {
                const targetId = button.getAttribute("data-password-toggle");
                const input = targetId ? document.getElementById(targetId) : null;
                if (!input) return;

                const isPassword = input.getAttribute("type") === "password";
                input.setAttribute("type", isPassword ? "text" : "password");
                button.setAttribute("aria-pressed", isPassword ? "true" : "false");
                button.setAttribute(
                    "aria-label",
                    isPassword ? "Ocultar contraseña" : "Mostrar contraseña"
                );
                const labelSpan = button.querySelector("[data-toggle-text]");
                if (labelSpan) {
                    labelSpan.textContent = isPassword ? "Ocultar" : "Ver";
                }
            });
        });

        // 2. Enfocar el resumen de errores del servidor cuando falla la validación tras POST
        const summary = document.querySelector(".auth-error-summary.validation-summary-errors");
        if (summary) {
            summary.focus();
        }
    });
})();

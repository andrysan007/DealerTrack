(function () {
    "use strict";
    var toggle = document.querySelector("[data-sidebar-toggle]");
    var sidebar = document.getElementById("app-sidebar");
    var backdrop = document.querySelector("[data-sidebar-close]");
    if (!toggle || !sidebar || !backdrop) {
        return;
    }
    function setOpen(open) {
        sidebar.classList.toggle("open", open);
        backdrop.classList.toggle("show", open);
        toggle.setAttribute("aria-expanded", open ? "true" : "false");
    }
    toggle.addEventListener("click", function () {
        setOpen(!sidebar.classList.contains("open"));
    });
    backdrop.addEventListener("click", function () {
        setOpen(false);
    });
    document.addEventListener("keydown", function (event) {
        if (event.key === "Escape" && sidebar.classList.contains("open")) {
            setOpen(false);
            toggle.focus();
        }
    });
})();

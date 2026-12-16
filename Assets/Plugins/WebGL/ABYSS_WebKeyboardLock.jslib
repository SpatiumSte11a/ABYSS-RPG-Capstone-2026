mergeInto(LibraryManager.library, {
    ABYSS_InstallWebKeyboardLock: function () {
        if (typeof window === "undefined" || window.__abyssWebKeyboardLockInstalled) return;
        window.__abyssWebKeyboardLockInstalled = true;

        var lockActive = false;
        function hasFullscreen() {
            return !!(document.fullscreenElement || document.webkitFullscreenElement);
        }

        function updateKeyboardLock() {
            var keyboard = navigator.keyboard;
            if (!keyboard || typeof keyboard.lock !== "function") return;

            if (!hasFullscreen()) {
                lockActive = false;
                if (typeof keyboard.unlock === "function") {
                    try { keyboard.unlock(); } catch (e) { /* unsupported */ }
                }
                return;
            }

            try {
                var result = keyboard.lock(["Escape"]);
                if (result && typeof result.then === "function") {
                    result.then(function () { lockActive = true; })
                          .catch(function () { lockActive = false; });
                }
            } catch (e) {
                lockActive = false;
            }
        }

        // Prevent the browser's default Esc action only after Keyboard Lock succeeds.
        // Do not stop propagation: Unity must still receive the key event.
        window.addEventListener("keydown", function (event) {
            if (lockActive && hasFullscreen() &&
                (event.key === "Escape" || event.code === "Escape")) {
                event.preventDefault();
            }
        }, true);

        document.addEventListener("fullscreenchange", updateKeyboardLock);
        document.addEventListener("webkitfullscreenchange", updateKeyboardLock);
        window.addEventListener("focus", updateKeyboardLock);
        updateKeyboardLock();
    }
});

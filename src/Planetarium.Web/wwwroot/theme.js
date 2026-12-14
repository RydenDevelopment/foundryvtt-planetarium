// Applies the theme to <html data-bs-theme>. "auto" follows the OS: light if it asks for light,
// otherwise dark (the default). Loaded in <head> so the page never flashes the wrong theme.
window.planetariumTheme = {
    apply(choice) {
        const root = document.documentElement;
        root.dataset.themeChoice = choice;
        const light = window.matchMedia('(prefers-color-scheme: light)').matches;
        root.setAttribute('data-bs-theme', choice === 'auto' ? (light ? 'light' : 'dark') : choice);
    },

    // Blazor's enhanced navigation patches <html> with the server's attributes on every page change,
    // which would undo apply(). Called after blazor.web.js: applies the theme again after each one.
    followNavigation() {
        Blazor.addEventListener('enhancedload', () =>
            window.planetariumTheme.apply(document.documentElement.dataset.themeChoice || 'auto'));
    }
};

(function () {
    const root = document.documentElement;
    window.planetariumTheme.apply(root.dataset.themeChoice || 'auto');
    window.matchMedia('(prefers-color-scheme: light)').addEventListener('change', () => {
        if (root.dataset.themeChoice === 'auto') window.planetariumTheme.apply('auto');
    });
})();

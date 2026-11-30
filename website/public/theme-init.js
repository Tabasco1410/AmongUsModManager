(() => {
  let storedTheme = null;
  try {
    storedTheme = localStorage.getItem('theme');
  } catch {
    // Keep the system preference when storage is unavailable.
  }

  const prefersDark = window.matchMedia('(prefers-color-scheme: dark)').matches;
  if (storedTheme === 'light' || (storedTheme !== 'dark' && !prefersDark)) {
    document.documentElement.classList.add('light');
  }
})();

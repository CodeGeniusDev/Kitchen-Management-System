/** @type {import('tailwindcss').Config} */
// Tailwind CSS v4 configuration.
// Only class names found in these files are generated.
// Palette: "Modern Fresh Kitchen" approved design system.
module.exports = {
  content: [
    "./Views/**/*.cshtml",
    "./wwwroot/js/**/*.js",
  ],
  theme: {
    extend: {
      colors: {
        forest: "#19352B",   // sidebar / dark card
        leaf:   "#2F7D5B",   // primary green / active states
        sage:   "#EAF4EE",   // light green surfaces
        app:    "#F6F8F6",   // app background
        card:   "#FFFFFF",
        ink:    "#24332C",   // dark text
        muted:  "#6B7B73",   // secondary text
        line:   "#DCE5DF",   // borders
        warn:   "#D99A2B",
        danger: "#C94C4C",
        info:   "#3978A8",
      },
      fontFamily: {
        sans: ["Inter", "ui-sans-serif", "system-ui", "-apple-system", "Segoe UI", "sans-serif"],
      },
      borderRadius: {
        xl2: "14px",
      },
      boxShadow: {
        card: "0 1px 3px rgba(25, 53, 43, 0.06), 0 1px 2px rgba(25, 53, 43, 0.04)",
        pop: "0 8px 24px rgba(25, 53, 43, 0.12)",
      },
    },
  },
  plugins: [],
};

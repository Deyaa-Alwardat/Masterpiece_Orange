# NEXUS concierge

The interface companion uses the transparent animation atlas `nexus-concierge-modest-v1.png`. The deployed copy is under `wwwroot/assets/assistant`.

The image is 1536 × 1024 pixels, arranged in four columns and two rows of 384 × 512 pixel frames. `wwwroot/js/nexus-companion.js` controls the idle, greeting and hide/return sequence. Shared companion styles position the decorative character without changing page layout.

Motion pauses for typing and scrolling and respects reduced-motion preferences. Opening the assistant cancels the decorative sequence.

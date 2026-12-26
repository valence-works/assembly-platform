/** How far from the end one may be, in pixels, and still count as reading the last message. */
const margin = 200;

/** Shows the end of a conversation, also when it grows, unless the founder is reading further up. */
export function keepAtEnd(conversation: HTMLElement | null) {
  if (!conversation) {
    return;
  }

  let height = 0;
  const observer = new ResizeObserver(() => {
    const isAtEnd = height === 0 || window.scrollY + window.innerHeight > height - margin;
    height = document.documentElement.scrollHeight;
    if (isAtEnd) {
      window.scrollTo(0, height);
    }
  });
  observer.observe(conversation);
  return () => observer.disconnect();
}

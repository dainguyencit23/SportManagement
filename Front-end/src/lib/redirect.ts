/** Only same-app paths are allowed, so a crafted link cannot send the user to another site. */
export function safeRedirect(value: string | null) {
  return value && value.startsWith('/') && !value.startsWith('//') ? value : '/';
}

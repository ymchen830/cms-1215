/** How a menu group or item is named everywhere: "中文 English". */
export function menuLabel(entry: { labelZh: string; labelEn: string }): string {
  return `${entry.labelZh} ${entry.labelEn}`;
}

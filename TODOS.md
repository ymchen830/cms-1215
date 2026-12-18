# TODOS

## Agent Token

### 儀表板日曆熱力圖

**What:** 在 Token 儀表板加一個 GitHub 風格的日曆熱力圖子元件，一格代表一天，顏色深淺代表費用，點某一天就跳到列表看當天明細。

**Why:** 一眼就能看出用量的高峰日。

**Context:** 直接使用 summary API 的 `Days`（每天一筆、已補零）。chart.js 沒有熱力圖，要用 CSS grid 自己畫；顏色依 dataviz 技能挑選，不能只靠顏色區分資訊。

**Effort:** M
**Priority:** P4
**Depends on:** Token 儀表板完成

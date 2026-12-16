/** One change of a record, from GET /api/rowaudit. */
export interface RowAuditEntry {
  /** ISO date-time without offset (server local time). */
  dateTime: string;
  userName: string;
  actionType: string;
  /** Insert / Delete: the record's name. Update: comma-separated changed columns. */
  actionDesc: string | null;
}

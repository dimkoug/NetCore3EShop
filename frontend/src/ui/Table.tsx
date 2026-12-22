import type { Key, ReactNode } from "react";

export interface Column<Row> { title: string; cell: (row: Row) => ReactNode; numeric?: boolean }
interface TableProps<Row> { caption: string; columns: Column<Row>[]; rows: Row[]; rowKey: (row: Row) => Key }

/**
 * Rows of data. The first column names the row. Where the table has less than 42rem, each row becomes a card. The roles are
 * spelled out because browsers forget that it is a table once its parts are laid out as blocks.
 */
export function Table<Row>({ caption, columns, rows, rowKey }: TableProps<Row>) {
    return (
        <div className="@container">
            <table role="table" className="w-full text-left @max-2xl:block">
                <caption className="sr-only">{caption}</caption>
                <thead role="rowgroup" className="@max-2xl:sr-only">
                    <tr role="row" className="border-b-2 border-ink">
                        {columns.map(({ title, numeric }) => (
                            <th key={title} role="columnheader" scope="col" className={`px-3 py-2 align-bottom ${numeric ? "text-right" : ""}`}>{title}</th>
                        ))}
                    </tr>
                </thead>
                <tbody role="rowgroup" className="@max-2xl:block">
                    {rows.map(row => (
                        <tr key={rowKey(row)} role="row" className="border-b border-line hover:bg-surface @max-2xl:block @max-2xl:py-3">
                            {columns.map(({ title, cell, numeric }, i) => i === 0
                                ? <th key={title} role="rowheader" scope="row" className="px-3 py-2 font-semibold wrap-anywhere @max-2xl:block @max-2xl:text-lg">{cell(row)}</th>
                                : (
                                    <td key={title} role="cell" className={`px-3 py-2 wrap-anywhere @max-2xl:flex @max-2xl:justify-between @max-2xl:gap-6 @max-2xl:py-1 ${numeric ? "tabular-nums @2xl:text-right" : ""}`}>
                                        <span aria-hidden="true" className="shrink-0 text-muted @2xl:hidden">{title}</span>
                                        <div className="@max-2xl:text-right">{cell(row)}</div>
                                    </td>
                                ))}
                        </tr>
                    ))}
                </tbody>
            </table>
        </div>
    );
}

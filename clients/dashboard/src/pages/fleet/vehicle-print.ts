import { parseCsv } from "./csv";

export function printVehicleCsv(csv: string, title: string, language: string, label: (column: string) => string) {
  const [columns, ...records] = parseCsv(csv);
  if (!columns?.length || records.some(record => record.length !== columns.length))
    throw new Error("Invalid vehicle report");

  const frame = document.createElement("iframe");
  frame.title = title;
  frame.setAttribute("sandbox", "allow-same-origin allow-modals");
  frame.className = "fixed h-px w-px border-0 opacity-0";
  frame.tabIndex = -1;
  document.body.append(frame);

  try {
    const output = frame.contentDocument;
    const printer = frame.contentWindow;
    if (!output || !printer) throw new Error("Printable document unavailable");
    output.title = title;
    output.documentElement.lang = language;
    output.documentElement.dir = language.startsWith("ar") ? "rtl" : "ltr";
    const style = output.createElement("style");
    style.textContent = `
      @page { size: landscape; margin: 10mm; }
      body { color: #171717; font: 10pt system-ui, sans-serif; }
      table { width: 100%; border-collapse: collapse; }
      th, td { border: 1px solid #888; padding: 3px; text-align: start; overflow-wrap: anywhere; }
      tr { break-inside: avoid; }
    `;
    output.head.append(style);
    const heading = output.createElement("h1");
    heading.textContent = title;
    const table = output.createElement("table");
    const header = table.createTHead().insertRow();
    for (const column of columns) {
      const cell = output.createElement("th");
      cell.scope = "col";
      cell.textContent = label(column);
      header.append(cell);
    }
    const body = table.createTBody();
    for (const record of records) {
      const row = body.insertRow();
      for (const value of record) {
        const cell = row.insertCell();
        cell.dir = "auto";
        cell.textContent = value;
      }
    }
    output.body.append(heading, table);

    const cleanup = () => frame.remove();
    printer.addEventListener("afterprint", cleanup, { once: true });
    window.setTimeout(cleanup, 180_000);
    printer.focus();
    printer.print();
  } catch (error) {
    frame.remove();
    throw error;
  }
}

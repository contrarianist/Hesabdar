import { useState, useEffect } from "react";
import { flushSync } from "react-dom";
import {
  FileSpreadsheet,
  Printer,
  ChevronLeft,
  ChevronRight,
} from "lucide-react";
import { api, ApiError, number } from "../../api";
import { Report, Filter, Row, toPersianDigits as digits } from "./model";

const amount = new Intl.NumberFormat("fa-IR", { maximumFractionDigits: 8 })
  .format;

function Transaction({ line }: { line: Row }) {
  return (
    <tr className={line.index ? "" : "summary"}>
      <td>{line.index ? number(line.index) : ""}</td>
      <td dir="ltr">{digits(line.number)}</td>
      <td dir="ltr">{digits(line.date)}</td>
      <td>{digits(line.description)}</td>
      <td>{amount(line.debit)}</td>
      <td>{amount(line.credit)}</td>
      <td>{amount(Math.abs(line.balance))}</td>
      <td className={line.balance > 0 ? "text-rose-700" : "text-emerald-700"}>
        {line.status}
      </td>
    </tr>
  );
}

export function Statement({
  report: r,
  filter: f,
}: {
  report: Report;
  filter: Filter;
}) {
  const [index, go] = useState(0),
    [saving, save] = useState(false),
    [notice, setNotice] = useState("");
  const [printed, setPrinted] = useState<Row[][]>();
  const pages = Math.max(1, Math.ceil(r.rows.length / f.rowsPerPage));
  const page = (i: number) =>
    r.rows.slice(i * f.rowsPerPage, (i + 1) * f.rowsPerPage);
  async function excel() {
    save(true);
    setNotice("");
    try {
      const result = await api<{ saved: boolean }>("ledger/export/excel", f);
      if (result.saved) setNotice("فایل اکسل ذخیره شد.");
    } catch (e) {
      setNotice(
        e instanceof ApiError ? e.message : "ذخیرهٔ فایل اکسل ناموفق بود.",
      );
    } finally {
      save(false);
    }
  }
  useEffect(() => {
    function before() {
      // First lay out the actual print rows. Long invoice annotations can reduce page capacity.
      flushSync(() => setPrinted([r.rows]));
      const heights = document.querySelectorAll(
        ".paper tbody tr:not(.summary)",
      );
      const result: Row[][] = [[]];
      let used = 0;
      const budget = ((f.hideHeader ? 248 : 223) * 96) / 25.4;
      r.rows.forEach((row, i) => {
        const height = heights[i]?.getBoundingClientRect().height || 23;
        if (
          used > 0 &&
          (result[result.length - 1].length >= f.rowsPerPage ||
            used + height > budget)
        ) {
          result.push([]);
          used = 0;
        }
        result[result.length - 1].push(row);
        used += height;
      });
      flushSync(() => setPrinted(result));
    }
    function after() {
      setPrinted(undefined);
    }
    window.addEventListener("beforeprint", before);
    window.addEventListener("afterprint", after);
    return () => {
      window.removeEventListener("beforeprint", before);
      window.removeEventListener("afterprint", after);
    };
  }, [f, r]);
  function sheet(rows: Row[], i: number, total: number) {
    const last = i === total - 1;
    const previous = i > 0 ? r.rows[rows[0].index - 2] : undefined;
    const carry = previous
      ? {
          ...previous,
          index: 0,
          number: "",
          date: "",
          description: "مانده از صفحه قبل",
          credit: 0,
          debit: 0,
        }
      : r.opening;
    return (
      <article
        key={i}
        className={
          "paper card p-5 " +
          (f.centerNumbers ? "center " : "") +
          (printed ? "printing" : "")
        }
      >
        <div className={f.hideHeader ? "no-print" : ""}>
          <div className="flex items-center justify-between font-bold gap-3">
            <span>{r.company}</span>
            <h2 className="text-xl">حساب معین</h2>
            <span>
              صفحه {number(i + 1)} از {number(total)}
            </span>
          </div>
          <div className="flex flex-wrap justify-between gap-2 my-3">
            <b>
              صورتحساب {r.name} · کد <bdi>{digits(r.code)}</bdi>
            </b>
            <span>{digits(r.range)}</span>
            <span>
              تاریخ تنظیم گزارش <bdi>{digits(r.printed)}</bdi>
            </span>
          </div>
          {r.contact && <p className="mb-3">{digits(r.contact)}</p>}
        </div>
        {r.warnings.map((w) => (
          <p key={w} className="text-amber-800">
            {w}
          </p>
        ))}
        <div className="overflow-auto">
          <table className="statement w-full">
            <thead>
              <tr>
                {[
                  "ردیف",
                  "شماره ثبت سند",
                  "تاریخ",
                  "شرح",
                  "بدهکار",
                  "بستانکار",
                  "باقیمانده",
                  "تش",
                ].map((c) => (
                  <th key={c}>{c}</th>
                ))}
              </tr>
            </thead>
            <tbody>
              {!f.omitCarry &&
                (i > 0 || (!f.hideTotals && f.mode !== "all")) && (
                  <Transaction line={carry} />
                )}
              {rows.map((line) => (
                <Transaction key={line.index} line={line} />
              ))}
              {!rows.length && (
                <tr>
                  <td colSpan={8}>گردشی در این محدوده ثبت نشده است.</td>
                </tr>
              )}
            </tbody>
            {last && !f.hideTotals && (
              <tfoot>
                <Transaction line={r.totals} />
              </tfoot>
            )}
          </table>
        </div>
        {last && !f.hideTotals && (
          <div className="mt-4 font-bold">
            مانده نهایی به حروف: {r.words} ({r.totals.status})
          </div>
        )}
      </article>
    );
  }
  return (
    <>
      <div className="flex gap-2 items-center flex-wrap no-print">
        <button className="primary" onClick={() => window.print()}>
          <Printer size={16} />
          چاپ / PDF
        </button>
        <button
          className="bg-white border text-emerald-800"
          disabled={saving}
          onClick={excel}
        >
          <FileSpreadsheet size={16} />
          {saving ? "در حال ذخیره…" : "خروجی اکسل"}
        </button>
        <div className="flex items-center mr-auto">
          <button
            disabled={index === 0}
            aria-label="صفحه قبل"
            onClick={() => go(index - 1)}
          >
            <ChevronRight size={18} />
          </button>
          {number(index + 1)} / {number(pages)}
          <button
            disabled={index + 1 === pages}
            aria-label="صفحه بعد"
            onClick={() => go(index + 1)}
          >
            <ChevronLeft size={18} />
          </button>
        </div>
      </div>
      {notice && (
        <p role="status" className="no-print">
          {notice}
        </p>
      )}
      {printed
        ? printed.map((rows, i) => sheet(rows, i, printed.length))
        : sheet(page(index), index, pages)}
    </>
  );
}

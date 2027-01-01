import { useEffect, useState } from "react";
import { flushSync } from "react-dom";
import {
  ArrowRight,
  FileText,
  Printer,
  Search,
  FileSpreadsheet,
  ChevronLeft,
  ChevronRight,
} from "lucide-react";
import { api, ApiError, number } from "../../api";
import { Choice, toPersianDigits as digits } from "../ledger/model";
import { JalaliField } from "../ledger/JalaliField";
import "./invoice.css";

type Contact = {
  name: string;
  economic: string;
  national: string;
  registration: string;
  postal: string;
  phone: string;
  fax: string;
  address: string;
};
type Amounts = {
  gross: number;
  discount: number;
  net: number;
  tax: number;
  total: number;
};
type Summary = {
  facType: string;
  facCode: string;
  label: string;
  date: string;
  customerCode: string;
  customerName: string;
  payment: string;
  voided: boolean;
  totals: Amounts;
};
type Detail = {
  header: Summary;
  seller: Contact;
  buyer: Contact;
  lines: {
    code: string;
    name: string;
    unit: string;
    quantity: number;
    unitPrice: number;
    amounts: Amounts;
  }[];
  notes: string;
  words: string;
};
const empty = {
  facType: "",
  fromNumber: "",
  toNumber: "",
  buyer: "",
  fromDate: "",
  toDate: "",
  item: "",
  payment: "",
  includeVoided: false,
};
const money = new Intl.NumberFormat("fa-IR", { maximumFractionDigits: 8 })
  .format;
const columns = [
  "ردیف",
  "کد کالا",
  "شرح کالا یا خدمت",
  "تعداد / مقدار",
  "واحد",
  "مبلغ واحد",
  "مبلغ کل",
  "مبلغ تخفیف",
  "مبلغ کل پس از کسر تخفیف",
  "جمع مالیات و عوارض",
  "جمع مبلغ کل بعلاوه جمع مالیات و عوارض با احتساب تخفیف",
];
function ContactBox({ title, p }: { title: string; p: Contact }) {
  return (
    <section>
      <h3>{title}</h3>
      <div className="grid grid-cols-3 gap-1">
        <span>
          نام شخص حقیقی یا حقوقی: <b>{p.name}</b>
        </span>
        <span>شماره اقتصادی: {digits(p.economic)}</span>
        <span>شماره ملی: {digits(p.national)}</span>
        <span>شماره ثبت: {digits(p.registration)}</span>
        <span>کد پستی ۱۰ رقمی: {digits(p.postal)}</span>
        <span>
          تلفن / نمابر: {digits([p.phone, p.fax].filter(Boolean).join(" / "))}
        </span>
        <span className="col-span-3">نشانی: {digits(p.address)}</span>
      </div>
    </section>
  );
}
function Totals({ a }: { a: Amounts }) {
  return (
    <>
      {[a.gross, a.discount, a.net, a.tax, a.total].map((x, i) => (
        <td key={i}>{money(x)}</td>
      ))}
    </>
  );
}
function Official({ invoice: d }: { invoice: Detail }) {
  const h = d.header;
  return (
    <article className="official">
      <div className="flex items-center justify-between mb-2">
        <b>
          شماره فاکتور: <bdi>{digits(h.facCode)}</bdi>
        </b>
        <h2 className="text-lg font-bold">
          فاکتور {h.label} کالا و خدمات {h.voided && " (ابطالی)"}
        </h2>
        <b>
          تاریخ: <bdi>{digits(h.date)}</bdi>
        </b>
      </div>
      <ContactBox title="مشخصات فروشنده" p={d.seller} />
      <ContactBox title="مشخصات خریدار" p={d.buyer} />
      <table>
        <thead>
          <tr>
            <th colSpan={11}>
              مشخصات کالا یا خدمات مورد معامله — کلیه مبالغ به ریال می‌باشد
            </th>
          </tr>
          <tr>
            {columns.map((c) => (
              <th key={c}>{c}</th>
            ))}
          </tr>
        </thead>
        <tbody>
          {d.lines.map((l, i) => (
            <tr key={i}>
              <td>{number(i + 1)}</td>
              <td>{digits(l.code)}</td>
              <td>{digits(l.name)}</td>
              <td>{money(l.quantity)}</td>
              <td>{l.unit}</td>
              <td>{money(l.unitPrice)}</td>
              <Totals a={l.amounts} />
            </tr>
          ))}
        </tbody>
        <tfoot>
          <tr>
            <td colSpan={6}>جمع کل</td>
            <Totals a={h.totals} />
          </tr>
        </tfoot>
      </table>
      <footer>
        <p>
          <b>مبلغ به حروف: </b>
          {d.words}
        </p>
        <p>
          شرایط و نحوه فروش: {h.payment === "cash" ? "☑" : "☐"} نقدی　{" "}
          {h.payment === "credit" ? "☑" : "☐"} غیر نقدی{" "}
          {h.payment === "unknown" && " (نامشخص)"}
        </p>
        <p>توضیحات: {digits(d.notes)}</p>
        <div className="grid grid-cols-2 text-center">
          <div>مهر و امضاء فروشنده</div>
          <div>مهر و امضاء خریدار</div>
        </div>
      </footer>
    </article>
  );
}

export function Invoices() {
  const [types, setTypes] = useState<Choice[]>([]);
  const [f, set] = useState(empty);
  const [rows, list] = useState<Summary[]>();
  const [preview, show] = useState<Detail[]>([]);
  const [busy, wait] = useState(false),
    [notice, notify] = useState("");
  const [page, go] = useState(0),
    [index, select] = useState(0);
  const step = 40;
  function fail(e: unknown) {
    notify(e instanceof ApiError ? e.message : "عملیات فاکتور انجام نشد.");
  }
  useEffect(() => {
    api<Choice[]>("invoices/types").then(setTypes).catch(fail);
  }, []);
  function change(p: Partial<typeof empty>) {
    set({ ...f, ...p });
    list(undefined);
    notify("");
    go(0);
  }
  async function run(action: "search" | "detail" | "batch" | "excel", i = 0) {
    wait(true);
    notify("");
    try {
      if (action === "search") {
        list(await api<Summary[]>("invoices", f));
        go(0);
      }
      if (action === "detail" && rows) {
        const h = rows[i];
        const d = await api<Detail>(
          "invoices/" +
            encodeURIComponent(h.facType) +
            "/" +
            encodeURIComponent(h.facCode),
        );
        select(i);
        show([d]);
      }
      if (action === "excel") {
        const { saved } = await api<{ saved: boolean }>(
          "invoices/export/excel",
          f,
        );
        if (saved) notify("فایل اکسل ذخیره شد.");
      }
      if (action === "batch") {
        const batch = await api<Detail[]>("invoices/batch", f);
        if (!batch.length) return;
        flushSync(() => show(batch));
        await document.fonts.ready;
        window.print();
      }
    } catch (e) {
      fail(e);
    } finally {
      wait(false);
    }
  }
  return (
    <section className="invoices space-y-4">
      <div className="no-print flex gap-2 flex-wrap items-center">
        <h1 className="text-xl font-bold flex gap-2 items-center ml-auto">
          <FileText className="text-indigo-700" />
          فاکتورها
        </h1>
        {preview.length > 0 ? (
          <>
            <button onClick={() => show([])}>
              <ArrowRight size={16} />
              بازگشت به فهرست
            </button>
            {preview.length === 1 && rows && (
              <>
                <button
                  aria-label="قبلی"
                  disabled={busy || !index}
                  onClick={() => run("detail", index - 1)}
                >
                  <ChevronRight size={16} />
                </button>
                {number(index + 1)} / {number(rows.length)}
                <button
                  aria-label="بعدی"
                  disabled={busy || index === rows.length - 1}
                  onClick={() => run("detail", index + 1)}
                >
                  <ChevronLeft size={16} />
                </button>
              </>
            )}
            <button className="primary" onClick={() => window.print()}>
              <Printer size={16} />
              چاپ / PDF
            </button>
          </>
        ) : (
          rows &&
          rows.length > 0 && (
            <>
              <button
                className="bg-white border text-emerald-800"
                disabled={busy}
                onClick={() => run("excel")}
              >
                <FileSpreadsheet size={16} />
                خروجی اکسل
              </button>
              <button
                className="primary"
                disabled={busy}
                onClick={() => run("batch")}
              >
                <Printer size={16} />
                چاپ دسته‌ای بازه فاکتورها
              </button>
            </>
          )
        )}
      </div>
      {notice && (
        <p className="no-print" role="status">
          {notice}
        </p>
      )}
      {busy && (
        <p role="status" className="text-indigo-700 no-print">
          در حال پردازش…
        </p>
      )}
      {preview.length ? (
        <div className="invoice-preview">
          {preview.map((d) => (
            <Official
              key={JSON.stringify([d.header.facType, d.header.facCode])}
              invoice={d}
            />
          ))}
        </div>
      ) : (
        <>
          <form
            className="card p-5 no-print"
            onSubmit={(e) => {
              e.preventDefault();
              void run("search");
            }}
          >
            <fieldset
              disabled={busy}
              className="grid grid-cols-2 xl:grid-cols-4 gap-4"
            >
              <label>
                نوع فاکتور
                <select
                  value={f.facType}
                  onChange={(e) => change({ facType: e.target.value })}
                >
                  <option value="">همه انواع</option>
                  {types.map((t) => (
                    <option key={t.code} value={t.code}>
                      {t.name}
                    </option>
                  ))}
                </select>
              </label>
              <label>
                از شماره فاکتور
                <input
                  dir="ltr"
                  value={f.fromNumber}
                  onChange={(e) => change({ fromNumber: e.target.value })}
                />
              </label>
              <label>
                تا شماره فاکتور
                <input
                  dir="ltr"
                  value={f.toNumber}
                  onChange={(e) => change({ toNumber: e.target.value })}
                />
              </label>
              <label>
                نحوه پرداخت
                <select
                  value={f.payment}
                  onChange={(e) => change({ payment: e.target.value })}
                >
                  <option value="">همه</option>
                  <option value="cash">نقدی</option>
                  <option value="credit">غیرنقدی</option>
                </select>
              </label>
              <label>
                طرف حساب
                <input
                  placeholder="نام یا کد شخص"
                  value={f.buyer}
                  onChange={(e) => change({ buyer: e.target.value })}
                />
              </label>
              <label>
                کالا یا خدمت
                <input
                  placeholder="نام یا کد کالا"
                  value={f.item}
                  onChange={(e) => change({ item: e.target.value })}
                />
              </label>
              <JalaliField
                required={false}
                label="از تاریخ"
                value={f.fromDate}
                change={(fromDate) => change({ fromDate })}
              />
              <JalaliField
                required={false}
                label="تا تاریخ"
                value={f.toDate}
                change={(toDate) => change({ toDate })}
              />
              <label className="flex items-center gap-2">
                <input
                  type="checkbox"
                  checked={f.includeVoided}
                  onChange={(e) => change({ includeVoided: e.target.checked })}
                />
                نمایش فاکتورهای ابطالی
              </label>
              <button className="primary mr-auto xl:col-span-3">
                <Search size={16} />
                جست‌وجوی فاکتورها
              </button>
            </fieldset>
          </form>
          {rows && (
            <div className="card no-print">
              <div className="flex items-center p-3">
                <b className="ml-auto">{number(rows.length)} فاکتور</b>
                <button disabled={!page} onClick={() => go(page - 1)}>
                  قبلی
                </button>
                <button
                  disabled={(page + 1) * step >= rows.length}
                  onClick={() => go(page + 1)}
                >
                  بعدی
                </button>
              </div>
              <div className="overflow-auto">
                <table className="w-full">
                  <thead>
                    <tr>
                      {[
                        "شماره",
                        "نوع",
                        "تاریخ",
                        "طرف حساب",
                        "پرداخت",
                        "جمع (ریال)",
                        "",
                      ].map((c) => (
                        <th key={c}>{c}</th>
                      ))}
                    </tr>
                  </thead>
                  <tbody>
                    {rows.slice(page * step, (page + 1) * step).map((h, i) => (
                      <tr
                        key={i}
                        className="cursor-pointer"
                        onClick={() => {
                          if (!busy) void run("detail", page * step + i);
                        }}
                      >
                        <td>{digits(h.facCode)}</td>
                        <td>
                          {h.label}{" "}
                          {h.voided && <b className="text-rose-700">ابطالی</b>}
                        </td>
                        <td dir="ltr">{digits(h.date)}</td>
                        <td>
                          {h.customerName} · {h.customerCode}
                        </td>
                        <td>
                          {h.payment === "cash"
                            ? "نقدی"
                            : h.payment === "credit"
                              ? "غیرنقدی"
                              : "—"}
                        </td>
                        <td>{money(h.totals.total)}</td>
                        <td>
                          <button className="p-1 text-indigo-700">
                            مشاهده
                          </button>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </div>
          )}
        </>
      )}
    </section>
  );
}

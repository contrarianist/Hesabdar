import { useEffect, useState } from "react";
import { Download, Search } from "lucide-react";
import { api, fa, number, Preview, Table } from "./api";

export function Inspector({ tables }: { tables: Table[] }) {
  const [query, search] = useState("");
  const [id, select] = useState(tables[0]?.id);
  const [preview, show] = useState<Preview>();
  const [message, setMessage] = useState("");
  const filtered = tables.filter((t) =>
    fa(t.schema + "." + t.name)
      .toLowerCase()
      .includes(fa(query.trim()).toLowerCase()),
  );
  const current = filtered.find((t) => t.id === id) ?? filtered[0];
  useEffect(() => {
    let live = true;
    show(undefined);
    setMessage("");
    if (current)
      api<Preview>("preview/" + current.id)
        .then((data) => {
          if (live) show(data);
        })
        .catch(() => {
          if (live) setMessage("خواندن جدول ناموفق بود.");
        });
    return () => {
      live = false;
    };
  }, [current]);
  async function save() {
    try {
      const { saved } = await api<{ saved: boolean }>("export", {});
      setMessage(saved ? "گزارش ساختار بدون داده‌های ردیف‌ها ذخیره شد." : "");
    } catch {
      setMessage("ذخیرهٔ گزارش ناموفق بود.");
    }
  }
  return (
    <>
      <div className="flex items-center justify-between mb-5">
        <h1 className="font-bold text-xl">بررسی ساختار دیتابیس</h1>
        <button className="primary" onClick={save}>
          <Download size={18} />
          خروجی ساختار (JSON)
        </button>
      </div>
      <p role="status">{message}</p>
      <div className="card flex overflow-hidden h-[65vh] mt-3">
        <section className="w-60 shrink-0 border-l flex flex-col">
          <label className="flex items-center m-3 border rounded-lg px-2">
            <Search size={17} />
            <input
              className="border-none w-full"
              placeholder="جست‌وجوی جدول"
              value={query}
              onChange={(e) => search(e.target.value)}
            />
          </label>
          <div className="overflow-auto px-2">
            {filtered.map((t) => (
              <button
                key={t.id}
                className={
                  "w-full justify-between " +
                  (current === t ? "bg-indigo-100 text-indigo-900" : "")
                }
                onClick={() => select(t.id)}
              >
                <bdi dir="ltr" className="truncate">
                  {fa(t.schema + "." + t.name)}
                </bdi>
                <span>{number(t.rows)}</span>
              </button>
            ))}
          </div>
        </section>
        <section className="min-w-0 flex flex-col flex-1">
          {!current ? (
            <p className="p-5">جدولی پیدا نشد.</p>
          ) : (
            <>
              <h2 className="p-4 font-bold">
                <bdi>{fa(current.name)}</bdi> · {number(current.rows)} ردیف ·
                پیش‌نمایش ۵۰ ردیف اول
              </h2>
              <div className="overflow-auto">
                {preview ? (
                  <table className="w-full">
                    <thead>
                      <tr>
                        {preview.columns.map((c, i) => (
                          <th key={i}>{c}</th>
                        ))}
                      </tr>
                    </thead>
                    <tbody>
                      {preview.rows.map((row, i) => (
                        <tr key={i}>
                          {row.map((v, j) => (
                            <td key={j} title={v ?? "NULL"}>
                              <bdi>{v ?? "—"}</bdi>
                            </td>
                          ))}
                        </tr>
                      ))}
                    </tbody>
                  </table>
                ) : (
                  !message && <p className="p-4">در حال خواندن…</p>
                )}
                {preview?.rows.length === 0 && (
                  <p className="p-4">جدول خالی است.</p>
                )}
              </div>
            </>
          )}
        </section>
      </div>
    </>
  );
}

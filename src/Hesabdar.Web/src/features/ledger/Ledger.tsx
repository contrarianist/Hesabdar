import { useEffect, useState } from "react";
import { BookOpen, ChevronDown, Search, SlidersHorizontal } from "lucide-react";
import { api, ApiError } from "../../api";
import { Choice, Filter, Report, options, Option, defaults } from "./model";
import { JalaliField } from "./JalaliField";
import { Statement } from "./Statement";
import "./ledger.css";

function message(e: unknown) {
  return e instanceof ApiError ? e.message : "ارتباط با دفتر معین برقرار نشد.";
}
function PartySearch({
  choose,
  onError,
}: {
  choose: (s: string) => void;
  onError: (s: string) => void;
}) {
  const [q, type] = useState("");
  const [open, toggle] = useState(false);
  const [active, focus] = useState(0);
  const [matches, set] = useState<Choice[]>([]);
  useEffect(() => {
    if (!open) return;
    let valid = true;
    const timeout = setTimeout(
      () =>
        api<Choice[]>("ledger/customers?q=" + encodeURIComponent(q))
          .then((data) => {
            if (valid) {
              set(data);
              focus(0);
            }
          })
          .catch((e) => {
            if (valid) onError(message(e));
          }),
      150,
    );
    return () => {
      valid = false;
      clearTimeout(timeout);
    };
  }, [q, open, onError]);
  function pick(p: Choice) {
    type(p.name + " · " + p.code);
    choose(p.code);
    toggle(false);
  }
  return (
    <div className="relative">
      <label>
        انتخاب شخص مورد نظر
        <input
          className="w-full"
          role="combobox"
          aria-controls="parties"
          aria-expanded={open}
          aria-autocomplete="list"
          aria-activedescendant={
            open && matches.length ? "party" + active : undefined
          }
          placeholder="نام یا کد شخص"
          value={q}
          autoComplete="off"
          required
          onFocus={(e) => {
            e.target.select();
            toggle(true);
          }}
          onBlur={() => toggle(false)}
          onChange={(e) => {
            type(e.target.value);
            choose("");
            set([]);
            toggle(true);
          }}
          onKeyDown={(e) => {
            if (e.key === "Escape") toggle(false);
            if (e.key === "ArrowDown" || e.key === "ArrowUp") {
              e.preventDefault();
              toggle(true);
              const i = Math.max(
                0,
                Math.min(
                  matches.length - 1,
                  active + (e.key === "ArrowDown" ? 1 : -1),
                ),
              );
              focus(i);
              document
                .getElementById("party" + i)
                ?.scrollIntoView({ block: "nearest" });
            }
            if (open && e.key === "Enter") {
              e.preventDefault();
              if (matches[active]) pick(matches[active]);
            }
          }}
        />
      </label>
      {open && (
        <div
          className="card absolute top-full w-full max-h-60 overflow-auto z-20 shadow-lg p-1"
          role="listbox"
          id="parties"
        >
          {matches.length === 0 && (
            <p className="p-3 text-slate-500">نتیجه‌ای برای نمایش نیست</p>
          )}
          {matches.map((p, i) => (
            <button
              type="button"
              key={p.code}
              role="option"
              aria-selected={active === i}
              id={"party" + i}
              onMouseDown={(e) => e.preventDefault()}
              onClick={() => pick(p)}
              className={
                "w-full justify-between " + (active === i ? "bg-indigo-50" : "")
              }
            >
              {p.name}
              <bdi>{p.code}</bdi>
            </button>
          ))}
        </div>
      )}
    </div>
  );
}
function choices(items: Choice[]) {
  return items.map((c) => (
    <option key={c.code} value={c.code}>
      {c.name === c.code ? c.name : c.name + " · " + c.code}
    </option>
  ));
}

export function Ledger() {
  const [groups, setGroups] = useState<Choice[]>([]),
    [brokers, setBrokers] = useState<Choice[]>([]);
  const [group, toggleGroup] = useState(false),
    [broker, toggleBroker] = useState(false);
  const [filter, set] = useState(defaults);
  const [busy, wait] = useState(false),
    [error, warn] = useState("");
  const [report, show] = useState<Report>();
  const [editing, edit] = useState(true);
  useEffect(() => {
    api<Choice[]>("ledger/groups")
      .then(setGroups)
      .catch((e) => warn(message(e)));
    api<Choice[]>("ledger/brokers")
      .then(setBrokers)
      .catch((e) => warn(message(e)));
  }, []);
  function change(values: Partial<Filter>) {
    set({ ...filter, ...values });
    warn("");
    show(undefined);
  }
  async function submit() {
    if (!filter.customerCode && !filter.groupCode) {
      warn("شخص یا گروه را از فهرست انتخاب کنید.");
      return;
    }
    wait(true);
    warn("");
    try {
      show(await api<Report>("ledger/report", filter));
      edit(false);
    } catch (e) {
      warn(message(e));
    } finally {
      wait(false);
    }
  }
  return (
    <section className="ledger space-y-4">
      <div className="flex justify-between items-center no-print">
        <h1 className="font-bold text-xl flex items-center gap-2">
          <BookOpen className="text-indigo-700" />
          دفتر معین
        </h1>
        {report && (
          <button className="border bg-white" onClick={() => edit(!editing)}>
            <SlidersHorizontal size={16} />
            تنظیم گزارش
          </button>
        )}
      </div>
      <form
        hidden={!editing}
        className="card p-5 space-y-4 no-print"
        onSubmit={(e) => {
          e.preventDefault();
          void submit();
        }}
      >
        <fieldset disabled={busy} className="space-y-5">
          <div className="grid grid-cols-2 gap-5">
            <div className="space-y-3">
              <label className="check">
                <input
                  type="checkbox"
                  checked={group}
                  onChange={(e) => {
                    toggleGroup(e.target.checked);
                    change({ groupCode: "", customerCode: "" });
                  }}
                />
                انتخاب گروهی
              </label>
              {group ? (
                <label>
                  گروه اشخاص
                  <select
                    required
                    value={filter.groupCode}
                    onChange={(e) => change({ groupCode: e.target.value })}
                  >
                    <option value="">
                      {groups.length
                        ? "انتخاب گروه"
                        : "گروهی در این نسخه پیدا نشد"}
                    </option>
                    {choices(groups)}
                  </select>
                </label>
              ) : (
                <PartySearch
                  choose={(customerCode) => change({ customerCode })}
                  onError={warn}
                />
              )}
            </div>
            <div className="space-y-3">
              <label className="check">
                <input
                  type="checkbox"
                  checked={broker}
                  disabled={!brokers.length}
                  onChange={(e) => {
                    toggleBroker(e.target.checked);
                    change({ brokerCode: "" });
                  }}
                />
                انتخاب واسطه
              </label>
              <label>
                واسطه / بازاریاب
                <select
                  disabled={!broker}
                  required={broker}
                  value={filter.brokerCode}
                  onChange={(e) => change({ brokerCode: e.target.value })}
                >
                  <option value="">
                    {brokers.length
                      ? "همهٔ واسطه‌ها"
                      : "اطلاعات واسطه موجود نیست"}
                  </option>
                  {choices(brokers)}
                </select>
              </label>
            </div>
          </div>
          <div className="bg-slate-50 p-4 rounded-xl space-y-3">
            <div className="flex flex-wrap gap-5">
              {[
                ["all", "کل حساب"],
                ["day", "در تاریخ"],
                ["dates", "مابین تاریخ‌ها"],
                ["documents", "مابین شماره سندها"],
              ].map(([mode, text]) => (
                <label key={mode} className="check">
                  <input
                    type="radio"
                    name="mode"
                    checked={filter.mode === mode}
                    onChange={() => change({ mode, from: "", to: "" })}
                  />
                  {text}
                </label>
              ))}
            </div>
            {filter.mode !== "all" && (
              <div className="grid grid-cols-2 gap-3">
                {filter.mode === "documents" ? (
                  <>
                    <label>
                      از شماره سند
                      <input
                        required
                        dir="ltr"
                        value={filter.from}
                        onChange={(e) => change({ from: e.target.value })}
                      />
                    </label>
                    <label>
                      تا شماره سند
                      <input
                        required
                        dir="ltr"
                        value={filter.to}
                        onChange={(e) => change({ to: e.target.value })}
                      />
                    </label>
                  </>
                ) : (
                  <>
                    <JalaliField
                      label={filter.mode === "day" ? "تاریخ" : "از تاریخ"}
                      value={filter.from}
                      change={(from) => change({ from })}
                    />
                    {filter.mode === "dates" && (
                      <JalaliField
                        label="تا تاریخ"
                        value={filter.to}
                        change={(to) => change({ to })}
                      />
                    )}
                  </>
                )}
              </div>
            )}
          </div>
          <div className="grid grid-cols-2 gap-5">
            <label>
              مرتب‌سازی بر اساس
              <select
                value={filter.sort}
                onChange={(e) => change({ sort: e.target.value })}
              >
                <option value="date">تاریخ ثبت</option>
                <option value="voucher">شماره سند</option>
                <option value="registration">شماره ثبت</option>
              </select>
            </label>
            <label>
              تعداد سطر در هر صفحه
              <input
                type="number"
                min={1}
                max={100}
                required
                value={filter.rowsPerPage || ""}
                onChange={(e) =>
                  change({ rowsPerPage: Number(e.target.value) })
                }
              />
            </label>
          </div>
          <details className="border-y py-2" open>
            <summary className="font-bold text-indigo-800 px-0">
              <ChevronDown size={16} />
              گزینه‌های نمایش و حسابداری
            </summary>
            <div className="grid grid-cols-2 gap-3 py-3">
              {(Object.keys(options) as Option[]).map((key) => (
                <label key={key} className="check">
                  <input
                    type="checkbox"
                    checked={filter[key]}
                    onChange={(e) => {
                      const checked = e.target.checked;
                      change({
                        [key]: checked,
                        ...(key === "onlyVoided" && checked
                          ? { includeVoided: true }
                          : key === "includeVoided" && !checked
                            ? { onlyVoided: false }
                            : {}),
                      });
                    }}
                  />
                  {options[key]}
                </label>
              ))}
            </div>
          </details>
          <button className="primary mr-auto" type="submit">
            <Search size={16} />
            {busy ? "در حال محاسبه…" : "نمایش دفتر معین"}
          </button>
        </fieldset>
      </form>
      {error && (
        <p className="text-rose-800 no-print" role="alert">
          {error}
        </p>
      )}
      {report && <Statement report={report} filter={filter} />}
    </section>
  );
}

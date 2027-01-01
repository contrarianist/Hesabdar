import { useState } from "react";
import { CalendarDays, ChevronLeft, ChevronRight } from "lucide-react";
import {
  toJalaali,
  toGregorian,
  jalaaliMonthLength,
  isValidJalaaliDate,
} from "jalaali-js";
import { toPersianDigits } from "./model";
import { number } from "../../api";

const months =
  "فروردین اردیبهشت خرداد تیر مرداد شهریور مهر آبان آذر دی بهمن اسفند".split(
    " ",
  );
const pad = (n: number) => String(n).padStart(2, "0");
export function JalaliField({
  label,
  value,
  change,
  required = true,
}: {
  label: string;
  required?: boolean;
  value: string;
  change: (s: string) => void;
}) {
  const [open, toggle] = useState(false);
  const [{ jy, jm }, set] = useState(toJalaali(new Date()));
  const first = toGregorian(jy, jm, 1);
  const offset = (new Date(first.gy, first.gm - 1, first.gd).getDay() + 1) % 7;
  function move(n: number) {
    const index = jy * 12 + jm - 1 + n;
    if (index >= 12 && index < 3177 * 12)
      set({ jy: Math.floor(index / 12), jm: (index % 12) + 1, jd: 1 });
  }
  return (
    <div
      className="relative"
      onBlur={(e) => {
        if (!e.currentTarget.contains(e.relatedTarget)) toggle(false);
      }}
      onKeyDown={(e) => {
        if (e.key === "Escape") toggle(false);
      }}
    >
      <label>
        {label}
        <input
          required={required}
          className="w-full pr-10"
          dir="ltr"
          placeholder="YYYY/MM/DD"
          value={value}
          onChange={(e) =>
            change(
              e.target.value.replace(/[۰-۹٠-٩]/g, (d) =>
                String(d.charCodeAt(0) % 16),
              ),
            )
          }
        />
      </label>
      <button
        type="button"
        className="absolute right-0 bottom-0 p-2.5 text-indigo-700"
        aria-label={"تقویم " + label}
        onClick={() => {
          const [y, m, d] = value.split("/").map(Number);
          if (isValidJalaaliDate(y, m, d)) set({ jy: y, jm: m, jd: d });
          toggle(!open);
        }}
      >
        <CalendarDays size={18} />
      </button>
      {open && (
        <div
          className="card absolute left-0 z-30 p-3 w-72 shadow-lg"
          role="dialog"
          aria-label="تقویم خورشیدی"
        >
          <div className="flex items-center justify-between">
            <button type="button" aria-label="ماه قبل" onClick={() => move(-1)}>
              <ChevronRight size={16} />
            </button>
            <b>
              {months[jm - 1]} {toPersianDigits(String(jy))}
            </b>
            <button type="button" aria-label="ماه بعد" onClick={() => move(1)}>
              <ChevronLeft size={16} />
            </button>
          </div>
          <div className="grid grid-cols-7 gap-1 text-center">
            {["ش", "ی", "د", "س", "چ", "پ", "ج"].map((day) => (
              <span key={day} className="text-slate-400">
                {day}
              </span>
            ))}
            {Array.from({ length: offset }, (_, i) => (
              <span key={"off" + i} />
            ))}
            {Array.from({ length: jalaaliMonthLength(jy, jm) }, (_, i) => {
              const s = jy + "/" + pad(jm) + "/" + pad(i + 1);
              return (
                <button
                  type="button"
                  className={
                    "p-2 justify-center " + (s === value ? "primary" : "")
                  }
                  key={s}
                  onClick={() => {
                    change(s);
                    toggle(false);
                  }}
                >
                  {number(i + 1)}
                </button>
              );
            })}
          </div>
        </div>
      )}
    </div>
  );
}

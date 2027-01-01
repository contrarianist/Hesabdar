import { Invoices } from "./features/invoices/Invoices";
import { Ledger } from "./features/ledger/Ledger";
import { useEffect, useState } from "react";
import { createRoot } from "react-dom/client";
import {
  BookOpen,
  Database,
  FileText,
  FolderOpen,
  Layers,
  Settings,
  ShieldCheck,
  Table2,
  UploadCloud,
} from "lucide-react";
import { api, ApiError, Backup, fa, number } from "./api";
import { Inspector } from "./Inspector";
import "./style.css";

type BackupState = {
  lastBackupPath: string | null;
  lastBackupExists: boolean;
  autoLoadLast: boolean;
};

const phases: Record<string, string> = {
  connect: "جست‌وجوی سرور محلی…",
  last: "بازیابی آخرین فایل پشتیبان…",
  save: "ذخیرهٔ تنظیمات…",
  inspect: "بررسی فایل پشتیبان…",
  restore: "بازیابی نسخهٔ موقت…",
};
const bridge = window.chrome?.webview;

function App() {
  const [state, setState] = useState<BackupState>();
  const [backup, setBackup] = useState<Backup>();
  const [page, tab] = useState<"loader" | "inspector" | "ledger" | "invoices">(
    "loader",
  );
  const [server, connected] = useState("");
  const [instance, edit] = useState("");
  const [sql, auth] = useState(false);
  const [busy, phase] = useState("connect");
  const [error, warn] = useState<ApiError>();
  const [cleanup, flag] = useState(false);
  const [drag, highlight] = useState(false);
  const [pending, queue] = useState(false);

  async function preferences(autoLoadLast?: boolean) {
    if (autoLoadLast !== undefined && state) {
      phase("save");
      setState({ ...state, autoLoadLast });
    }
    try {
      const saved = await api<BackupState>(
        "state",
        autoLoadLast === undefined ? undefined : { autoLoadLast },
      );
      setState(saved);
      return saved;
    } catch (e) {
      if (autoLoadLast !== undefined) setState(state);
      warn(e instanceof ApiError ? e : new ApiError("دسترسی به تنظیمات فایل ناموفق بود."));
    } finally {
      if (autoLoadLast !== undefined) phase("");
    }
  }

  async function connect(data?: FormData) {
    phase("connect");
    warn(undefined);
    connected("");
    try {
      const result = await api<{ server: string }>("connect", {
        server: instance.trim(),
        ...(sql
          ? { user: data?.get("user"), password: data?.get("password") }
          : {}),
      });
      connected(result.server);
      const saved = await preferences();
      if (!data && saved?.autoLoadLast && saved.lastBackupExists)
        await load("load-last");
    } catch (e) {
      warn(
        new ApiError(
          "اتصال برقرار نشد. سرور محلی و روش ورود را در تنظیمات بررسی کنید.",
          e instanceof ApiError ? e.details : undefined,
        ),
      );
    } finally {
      phase("");
    }
  }
  async function load(path = "system/pick-backup-file") {
    phase(path === "load-last" ? "last" : "inspect");
    warn(undefined);
    try {
      const result = await api<Backup | { cancelled: true }>(path, {});
      if (!("cancelled" in result)) {
        setBackup(result);
        tab("loader");
        await preferences();
        if (result.remembered === false)
          warn(new ApiError("فایل بازیابی شد اما مسیر آن ذخیره نشد."));
      }
    } catch (e) {
      warn(e instanceof ApiError ? e : new ApiError("خواندن فایل ناموفق بود."));
    } finally {
      phase("");
    }
  }
  useEffect(() => {
    function receive({ data }: MessageEvent<string>) {
      if (data === "drop") queue(true);
      if (data === "cleanup") flag(true);
      if (data === "restore") phase(current => current === "last" ? current : data);
    }
    bridge?.addEventListener("message", receive);
    void connect();
    return () => bridge?.removeEventListener("message", receive);
  }, []);
  useEffect(() => {
    if (pending && !busy && server) {
      queue(false);
      void load("drop");
    }
  }, [pending, busy, server]);
  const disabled = !!busy || !server;
  const info = backup && [
    ["پایگاه اصلی", fa(backup.header.database)],
    ["تاریخ پشتیبان", new Date(backup.header.date).toLocaleDateString("fa-IR")],
    ["تعداد جدول‌ها", number(backup.tables.length)],
    ["نسخه SQL", backup.header.version],
    ["نام شرکت", backup.profile.company],
    ["سال مالی", backup.profile.year],
  ];
  return (
    <div
      className="flex min-h-screen"
      onDragOver={(e) => {
        e.preventDefault();
        highlight(true);
      }}
      onDragLeave={(e) => {
        if (!e.relatedTarget) highlight(false);
      }}
      onDrop={(e) => {
        e.preventDefault();
        highlight(false);
        if (e.dataTransfer.files.length === 1 && (!busy || busy === "connect"))
          bridge?.postMessageWithAdditionalObjects("drop", [
            e.dataTransfer.files[0],
          ]);
        else warn(new ApiError("پس از پایان عملیات، یک فایل را رها کنید."));
      }}
    >
      <aside className="w-56 shrink-0 bg-white border-l p-4 flex flex-col gap-2">
        <div className="flex items-center gap-3 text-xl font-bold text-indigo-800 p-3 mb-8">
          <Layers />
          حسابدار
        </div>
        <button
          className={page === "loader" ? "bg-indigo-50 text-indigo-800" : ""}
          onClick={() => tab("loader")}
        >
          <Database size={18} />
          بارگذاری بکاپ
        </button>
        <button
          disabled={!backup || !!busy}
          className={page === "ledger" ? "bg-indigo-50 text-indigo-800" : ""}
          onClick={() => tab("ledger")}
        >
          <BookOpen size={18} />
          دفتر معین
        </button>
        <button
          disabled={!backup || !!busy}
          className={page === "invoices" ? "bg-indigo-50 text-indigo-800" : ""}
          onClick={() => tab("invoices")}
        >
          <FileText size={18} />
          فاکتورها
        </button>
        <button
          disabled={!backup || !!busy}
          className={page === "inspector" ? "bg-indigo-50 text-indigo-800" : ""}
          onClick={() => tab("inspector")}
        >
          <Table2 size={18} />
          بررسی ساختار دیتابیس
        </button>
        <p className="mt-auto flex items-center gap-2 text-emerald-800 p-3">
          <ShieldCheck size={18} />
          فقط خواندنی و محلی
        </p>
      </aside>
      <main className="min-w-0 flex-1">
        <header className="flex justify-between items-center border-b bg-white px-7 py-3">
          <span className="truncate">
            {backup ? (
              <>
                <bdi>{fa(backup.file)}</bdi> /{" "}
                <bdi>{fa(backup.header.database)}</bdi>
              </>
            ) : (
              "فایلی بارگذاری نشده است"
            )}
          </span>
          <button
            disabled={disabled}
            onClick={() => load()}
            className="text-indigo-700 shrink-0"
          >
            <FolderOpen size={18} />
            تغییر فایل بکاپ
          </button>
        </header>
        <div className="p-7 max-w-[1500px] mx-auto">
          {error && (
            <div role="alert" className="mb-4 text-rose-800">
              <p>{error.message}</p>
              {error.details && (
                <p
                  dir="ltr"
                  className="mt-1 break-words text-left text-xs text-slate-500"
                >
                  {error.details}
                </p>
              )}
            </div>
          )}
          {cleanup && (
            <p className="mb-4 text-amber-900">
              پاک‌سازی کامل نشد. دسترسی سرور را بررسی کنید.
            </p>
          )}
          {busy && (
            <p role="status" className="mb-4 text-indigo-700 animate-pulse">
              {phases[busy]}
            </p>
          )}
          {page === "invoices" && backup ? (
            <Invoices />
          ) : page === "ledger" && backup ? (
            <Ledger />
          ) : page === "inspector" && backup ? (
            <Inspector tables={backup.tables} />
          ) : (
            <div className="max-w-3xl mx-auto space-y-5">
              <h1 className="text-2xl font-bold mt-6">
                بارگذاری فایل پشتیبان هلو
              </h1>
              <section
                className={
                  "card p-9 flex flex-col items-center border-dashed border-2 " +
                  (drag
                    ? "bg-indigo-100 border-indigo-600"
                    : "border-indigo-200")
                }
              >
                <UploadCloud size={44} className="text-indigo-600 mb-4" />
                <h2 className="text-lg font-bold">
                  فایل پشتیبان را اینجا رها کنید
                </h2>
                <p className="text-slate-600 mt-2 mb-6">
                  فایل‌های BAK و فایل‌های بدون پسوند مانند AutoHoloo1 پذیرفته
                  می‌شوند.
                </p>
                <button
                  disabled={disabled}
                  className="primary"
                  onClick={() => load()}
                >
                  <FolderOpen size={18} />
                  انتخاب فایل پشتیبان
                </button>
              </section>
              {state && (
                <section className="card p-4 space-y-2">
                  <label className="flex items-center gap-2">
                    <input
                      type="checkbox"
                      checked={state.autoLoadLast}
                      disabled={!!busy}
                      onChange={(e) => void preferences(e.target.checked)}
                    />
                    بارگذاری خودکار آخرین فایل هنگام اجرای برنامه
                  </label>
                  {state.lastBackupPath && (
                    <p className="text-sm text-slate-600 break-all">
                      آخرین فایل پشتیبان <bdi dir="ltr">{state.lastBackupPath}</bdi>
                    </p>
                  )}
                  {state.lastBackupPath && !state.lastBackupExists && (
                    <p role="status" className="text-sm text-amber-900">
                      فایل پشتیبان قبلی در مسیر ذخیره‌شده پیدا نشد.
                    </p>
                  )}
                </section>
              )}
              {backup && (
                <section className="card p-5">
                  <div className="flex items-center justify-between">
                    <strong className="text-emerald-700">
                      آمادهٔ بررسی · <bdi>{backup.server}</bdi>
                    </strong>
                    <button
                      className="primary"
                      disabled={!!busy}
                      onClick={() => tab("inspector")}
                    >
                      مشاهدهٔ جدول‌ها
                    </button>
                  </div>
                  <dl className="grid grid-cols-3 gap-4 mt-4">
                    {info?.map(
                      ([k, v]) =>
                        v && (
                          <div key={k}>
                            <dt className="text-slate-500">{k}</dt>
                            <dd className="font-bold mt-1">
                              <bdi>{v}</bdi>
                            </dd>
                          </div>
                        ),
                    )}
                  </dl>
                </section>
              )}
              <details className="card p-2" open={!busy && !server}>
                <summary>
                  <Settings size={18} />
                  تنظیمات اتصال
                  <span className="mr-auto text-emerald-800">
                    {server ? "متصل به " : ""}
                    <bdi>{server}</bdi>
                  </span>
                </summary>
                <form
                  className="grid grid-cols-2 gap-3 p-4"
                  onSubmit={(e) => {
                    e.preventDefault();
                    void connect(new FormData(e.currentTarget));
                  }}
                >
                  <input
                    aria-label="سرور محلی"
                    dir="ltr"
                    placeholder="تشخیص خودکار"
                    value={instance}
                    onChange={(e) => edit(e.target.value)}
                  />
                  <select
                    aria-label="روش ورود"
                    onChange={(e) => auth(e.target.value === "sql")}
                  >
                    <option value="win">حساب ویندوز</option>
                    <option value="sql">حساب SQL Server</option>
                  </select>
                  {sql && (
                    <>
                      <input name="user" required placeholder="نام کاربری" />
                      <input
                        type="password"
                        name="password"
                        autoComplete="off"
                        placeholder="گذرواژه"
                      />
                    </>
                  )}
                  <button className="primary justify-center" disabled={!!busy}>
                    برقراری اتصال
                  </button>
                </form>
              </details>
            </div>
          )}
        </div>
      </main>
    </div>
  );
}
createRoot(document.getElementById("root")!).render(<App />);

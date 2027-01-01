export type Choice = { name: string; code: string };
export const options = {
  excludeDrafts: "بدون سندهای موقت",
  fixedNumbers: "نمایش اسناد با شماره ثابت",
  lineComments: "با توضیحات ردیف",
  headerComments: "شرح با توضیحات کل سند",
  netAmount: "نمایش مبلغ خالص فاکتور پس از کسر تخفیف",
  hideHeader: "عدم نمایش تیتر گزارش در چاپ",
  invoiceComments: "نمایش توضیحات فاکتور",
  taxId: "نمایش شماره مالیاتی",
  includeVoided: "نمایش با فاکتورهای ابطالی",
  onlyVoided: "فقط فاکتورهای ابطالی",
  expand: "نمایش معین به‌همراه کالا و اسناد",
  hideTotals: "عدم نمایش جمع بد / بس اولیه و مانده نهایی",
  omitCarry: "بدون احتساب سطر منقول از صفحه قبل",
  centerNumbers: "وسط‌چین ستون اعداد",
};
export type Option = keyof typeof options;
export type Filter = {
  customerCode: string;
  groupCode: string;
  brokerCode: string;
  mode: string;
  sort: string;
  from: string;
  to: string;
  rowsPerPage: number;
} & Record<Option, boolean>;
export const defaults: Filter = {
  customerCode: "",
  groupCode: "",
  brokerCode: "",
  mode: "all",
  sort: "date",
  from: "",
  to: "",
  rowsPerPage: 30,
  ...(Object.fromEntries(
    Object.keys(options).map((k) => [k, k === "lineComments"]),
  ) as Record<Option, boolean>),
};
export type Row = {
  index: number;
  number: string;
  date: string;
  description: string;
  debit: number;
  credit: number;
  balance: number;
  status: string;
};
export type Report = {
  company: string;
  name: string;
  code: string;
  contact: string;
  printed: string;
  range: string;
  opening: Row;
  rows: Row[];
  totals: Row;
  words: string;
  warnings: string[];
};
export const toPersianDigits = (s: string) =>
  s.replace(/[0-9]/g, (x) => "۰۱۲۳۴۵۶۷۸۹"[Number(x)]);

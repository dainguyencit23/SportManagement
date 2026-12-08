process.env.NODE_TLS_REJECT_UNAUTHORIZED = "0"; 
process.removeAllListeners("warning"); 

const baseUrl = (process.env.API_URL ?? "https://localhost:7005").replace(/\/$/, "");
const [paymentUrl, codeArg, flag] = process.argv.slice(2);
const responseCode = codeArg && !codeArg.startsWith("--") ? codeArg : "00";
const infoOnly = [codeArg, flag].includes("--info");

if (!paymentUrl) {
  console.error('Usage: node mock-vnpay-pay.mjs "<paymentUrl>" [00|24|51|11|99] [--info]');
  process.exit(1);
}

const query = new URL(paymentUrl).searchParams;
const parameters = {};
for (const [key, value] of query) if (key.startsWith("vnp_")) parameters[key] = value;
if (Object.keys(parameters).length === 0) {
  console.error("paymentUrl has no vnp_* parameters.");
  process.exit(1);
}

async function show(label, response) {
  const text = await response.text();
  let body = text;
  try { body = JSON.stringify(JSON.parse(text), null, 2); } catch {  }
  console.log(`\n${label}: HTTP ${response.status}`);
  if (body) console.log(body);
  return text;
}

const info = await fetch(`${baseUrl}/api/mock-vnpay/pay?${new URLSearchParams(parameters)}`);
await show("GET /api/mock-vnpay/pay", info);
if (infoOnly || !info.ok) process.exit(info.ok ? 0 : 1);

const complete = await fetch(`${baseUrl}/api/mock-vnpay/complete`, {
  method: "POST",
  headers: { "Content-Type": "application/json" },
  body: JSON.stringify({ parameters, responseCode }),
});
const completeText = await show(`POST /api/mock-vnpay/complete (responseCode ${responseCode})`, complete);
if (!complete.ok) process.exit(1);

const { returnUrl } = JSON.parse(completeText);
const ret = await fetch(returnUrl, { redirect: "manual" });
console.log(`\nGET returnUrl: HTTP ${ret.status}`);
const location = ret.headers.get("location");
if (location) console.log(`Redirect to: ${location}`);
else await show("Return body", ret);

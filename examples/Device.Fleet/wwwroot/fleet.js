const NAMES = { highTemperature: "High temperature", lowBattery: "Low battery", offline: "Offline" };

const whole = new Intl.NumberFormat("en");
const decimal = new Intl.NumberFormat("en", { minimumFractionDigits: 1, maximumFractionDigits: 1 });
const time = new Intl.DateTimeFormat("en", { timeStyle: "medium", hourCycle: "h23" });

const element = (id) => document.getElementById(id);

// Values always go in as text, never as HTML.
const show = (id, text) => {
  element(id).textContent = text;
};

const showConnection = (state, text) => {
  const connection = element("connection");
  if (connection.dataset.state !== state) {
    connection.dataset.state = state;
    connection.textContent = text;
  }
};

const showFleet = (fleet) => {
  const { temperature, readings } = fleet;
  show("online", whole.format(fleet.online));
  show("devices", `of ${whole.format(fleet.devices)}`);
  show("temperature", temperature ? `${decimal.format(temperature.mean)} °C` : "–");
  show(
    "temperature-range",
    temperature
      ? `from ${decimal.format(temperature.lowest)} to ${decimal.format(temperature.highest)} °C`
      : "No device is online",
  );
  show("tick", `${decimal.format(fleet.tickMilliseconds)} ms`);
  show("snapshot", fleet.snapshotAt ? `Saved at ${time.format(new Date(fleet.snapshotAt))}` : "Not saved yet");
  show("applied", whole.format(readings.applied));
  show("ignored", `${whole.format(readings.ignored)} ignored`);
};

const createRow = ({ at, device, alerts }) => {
  const row = document.createElement("tr");
  row.insertCell().textContent = time.format(new Date(at));
  row.insertCell().textContent = device;
  const cell = row.insertCell();
  if (alerts.length === 0) {
    cell.textContent = "None";
  }

  alerts.forEach((alert, index) => {
    const name = document.createElement("span");
    name.dataset.alert = alert;
    name.textContent = NAMES[alert];
    cell.append(index > 0 ? ", " : "", name);
  });
  return row;
};

const showAlerts = ({ active, recent }) => {
  show("high-temperature", whole.format(active.highTemperature));
  show("low-battery", whole.format(active.lowBattery));
  show("offline", whole.format(active.offline));
  element("recent").replaceChildren(...recent.slice(0, 20).map(createRow));
  element("recent-empty").hidden = recent.length > 0;
};

const describeDevice = async (number) => {
  const response = await fetch(`/devices/${number}`);
  if (response.status === 404) {
    return `Device ${number} never reported.`;
  }

  if (!response.ok) {
    return "The service could not answer. Try again.";
  }

  const { temperature, battery, receivedAt, alerts } = await response.json();
  const names = alerts.map((alert) => NAMES[alert]).join(", ") || "no alerts";
  return (
    `Device ${number}: ${decimal.format(temperature)} °C, battery at ${decimal.format(battery)}%, ` +
    `last reading at ${time.format(new Date(receivedAt))}, ${names}.`
  );
};

element("device-form").addEventListener("submit", async (event) => {
  event.preventDefault();
  try {
    show("device-state", await describeDevice(element("device").valueAsNumber));
  } catch {
    show("device-state", "The service did not answer.");
  }
});

// The browser connects again by itself.
const events = new EventSource("/events");
events.addEventListener("open", () => showConnection("live", "Live"));
events.addEventListener("error", () => showConnection("lost", "Connection lost. The numbers below are old."));
events.addEventListener("fleet", (event) => {
  const { fleet, alerts } = JSON.parse(event.data);
  showFleet(fleet);
  showAlerts(alerts);
});

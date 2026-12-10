// Sketch untuk Board: ESP32 Dev Module (esp32dev)
// Serial ke aplikasi desktop: 115200 bps.
// Hubungkan fan melalui MOSFET/driver yang sesuai, bukan langsung ke pin ESP32.
constexpr uint8_t FAN_PWM_PIN = 25;
constexpr uint8_t ALARM_PIN = 26;
constexpr unsigned long SENSOR_INTERVAL_MS = 2000;

unsigned long lastSensorReadAt = 0;

// Uncomment baris di bawah jika menggunakan sensor DHT11/DHT22:
// #include <DHT.h>
// #define DHTPIN 4
// #define DHTTYPE DHT11
// DHT dht(DHTPIN, DHTTYPE);

void setup() {
  Serial.begin(115200);
  delay(1000); // Tunggu koneksi serial stabil setelah reset/boot

  pinMode(FAN_PWM_PIN, OUTPUT);
  pinMode(ALARM_PIN, OUTPUT);
  analogWrite(FAN_PWM_PIN, 0);
  digitalWrite(ALARM_PIN, LOW);
  Serial.setTimeout(50);

  // dht.begin(); // Aktifkan jika memakai sensor DHT
}

void handleCommand(String command) {
  command.trim();
  command.toUpperCase();

  if (command == "FAN_ON") {
    analogWrite(FAN_PWM_PIN, 255);
    digitalWrite(ALARM_PIN, LOW);
    Serial.println("ACK:FAN_ON");
  } else if (command == "FAN_OFF") {
    analogWrite(FAN_PWM_PIN, 0);
    digitalWrite(ALARM_PIN, LOW);
    Serial.println("ACK:FAN_OFF");
  } else if (command == "ALARM") {
    digitalWrite(ALARM_PIN, HIGH);
    Serial.println("ACK:ALARM");
  } else if (command.startsWith("PWM:")) {
    const char* valueText = command.c_str() + 4;
    char* end = nullptr;
    long pwm = strtol(valueText, &end, 10);
    if (valueText == end || *end != '\0' || pwm < 0 || pwm > 255) {
      Serial.println("ERROR:PWM must be 0..255");
      return;
    }

    analogWrite(FAN_PWM_PIN, static_cast<int>(pwm));
    digitalWrite(ALARM_PIN, LOW);
    Serial.printf("ACK:PWM:%ld\n", pwm);
  } else {
    Serial.print("ERROR:Unknown command: ");
    Serial.println(command);
  }
}

void loop() {
  while (Serial.available() > 0) {
    String command = Serial.readStringUntil('\n');
    if (command.length() > 0) {
      handleCommand(command);
    }
  }

  unsigned long now = millis();
  if (now - lastSensorReadAt < SENSOR_INTERVAL_MS) {
    return;
  }
  lastSensorReadAt = now;

  // Mode simulasi (aman dicoba langsung tanpa sensor eksternal):
  // Menghasilkan variasi suhu antara 28.0°C (Normal) hingga 38.0°C (Bahaya)
  float suhu = 28.0 + (random(0, 101) / 10.0);

  // Jika menggunakan sensor DHT11/DHT22, ganti baris di atas dengan:
  // float suhu = dht.readTemperature();
  // if (isnan(suhu)) {
  //   Serial.println("Error: Gagal membaca sensor DHT");
  //   return;
  // }

  Serial.print("Suhu: ");
  Serial.println(suhu, 1);

}

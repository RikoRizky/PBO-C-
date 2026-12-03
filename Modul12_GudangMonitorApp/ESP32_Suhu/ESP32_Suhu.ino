// Sketch untuk Board: ESP32 Dev Module (esp32dev)
// Mengirim data suhu ke aplikasi desktop C# (GudangMonitorApp) melalui Serial UART 9600 bps.

// Uncomment baris di bawah jika menggunakan sensor DHT11/DHT22:
// #include <DHT.h>
// #define DHTPIN 4
// #define DHTTYPE DHT11
// DHT dht(DHTPIN, DHTTYPE);

void setup() {
  Serial.begin(115200);
  delay(1000); // Tunggu koneksi serial stabil setelah reset/boot

  // dht.begin(); // Aktifkan jika memakai sensor DHT
}

void loop() {
  // Mode simulasi (aman dicoba langsung tanpa sensor eksternal):
  // Menghasilkan variasi suhu antara 28.0°C (Normal) hingga 38.0°C (Bahaya)
  float suhu = 28.0 + (random(0, 101) / 10.0);

  // Jika menggunakan sensor DHT11/DHT22, ganti baris di atas dengan:
  // float suhu = dht.readTemperature();
  // if (isnan(suhu)) {
  //   Serial.println("Error: Gagal membaca sensor DHT");
  //   delay(2000);
  //   return;
  // }

  Serial.print("Suhu: ");
  Serial.println(suhu, 1);

  delay(2000); // Kirim data setiap 2 detik
}

# ⚡ Flyx Browser — Ultra-Lightweight Autonomous Web Browser

**Flyx Browser** to wyspecjalizowana, ultra-lekka przeglądarka internetowa nowej generacji zaprojektowana z myślą o **minimalnym zużyciu pamięci RAM i procesora (CPU)** oraz **zaawansowanej, natywnej kontroli procesów otwartych kart**.

Tradycyjne przeglądarki (Chrome, Edge, Brave, Opera) zużywają od kilkuset megabajtów do nawet kilku gigabajtów RAM-u już przy kilkunastu kartach. **Flyx Browser** rozwiązuje ten problem na poziomie architektury systemowej.

---

## 🚀 Główne Cechy i Innowacje Flyx Browser

### 1. 💤 Architektura Wirtualizacji i Głębokiego Uśpienia Kart (0 MB RAM)
* Karta, która nie jest aktywnie używana przez określony czas (np. 30 sek w trybie Ultra, 2 min w trybie Eco), przechodzi w tryb **Deep Hibernation**.
* Jej stan (URL, pozycja, tytuł) jest zabezpieczony, a silnik renderujący zostaje całkowicie **zamrożony lub zniszczony**. Karta w tle zużywa **0 MB RAM**!
* Po ponownym kliknięciu na kartę, następuje natychmiastowe wznowienie.
* **Możesz mieć otwarte 50 lub 100 kart**, a przeglądarka zużyje tylko tyle pamięci, ile 1–2 aktywne karty (zamiast 6–10 GB!).
* Karty odtwarzające dźwięk/muzykę (np. YouTube, podcasty) są inteligentnie wykrywane i **nigdy nie są usypiane w tle**.

### 2. ⚡ Natywne Oczyszczanie Pamięci (Deep Memory Optimizer)
* Wykorzystuje niskopoziomowe wywołania Win32 API (`EmptyWorkingSet`, `SetProcessWorkingSetSize`) w połączeniu z wymuszonym odśmiecaniem silnika V8 JavaScript.
* Jednym kliknięciem przycisku **`🧹 Oczyść RAM`** lub skrótem klawiszowym **`Ctrl + M`** przeglądarka natychmiast uwalnia dziesiątki/setki megabajtów nieużywanych stron pamięci z powrotem do systemu operacyjnego.

### 3. 🛡️ Flyx Shield — Wbudowana Zapora Bloatware & Ad-Block
* Znaczna część obciążenia pamięci na współczesnych stronach pochodzi z ciężkich skryptów śledzących, koparek kryptowalut, pikseli analitycznych i reklam wideo.
* **Flyx Shield** przechwytuje zapytania na poziomie sieciowym zanim silnik w ogóle zaalokuje dla nich pamięć i przetworzy drzewo DOM.
* Efekt: **3–5x szybsze ładowanie stron i 50–70% mniejsze zużycie pamięci** na ciężkich portalach.

### 4. 📊 Wbudowany Menedżer Zadań i Kontroli Procesów (`Ctrl + Shift + E`)
* Zintegrowany, wysuwany boczny panel kontroli procesów w czasie rzeczywistym:
  * Monitorowanie zużycia RAM (Working Set) i CPU (%) z podziałem na powłokę UI, silnik główny, akcelerację GPU i poszczególne karty.
  * Porównanie oszczędności względem standardowego Chrome.
  * Przyciski natychmiastowej reakcji dla każdego procesu:
    * ⚡ **Trim**: Natychmiastowe wyczyszczenie pamięci podręcznej danego procesu.
    * 💤 **Hibernate**: Wymuszenie uśpienia karty.
    * 🛑 **Kill**: Błyskawiczne ubicie zawieszonego procesu renderera bez zamykania całej przeglądarki.

### 5. 🌿 Profile Energetyczne (Eco Modes)
* 🌿 **Zrównoważony (Balanced)**: Automatyczne uśpienie po 2 minutach, tło o niskim priorytecie pamięciowym.
* ⚡ **Ultra-Eco**: Uśpienie już po 30 sekundach, agresywna utylizacja instancji WebView, ultra-rygorystyczny limit pamięci V8.
* 🚀 **Maksymalna Wydajność (Performance)**: Wyłączone automatyczne usypianie, priorytet dla gier i ciężkich aplikacji webowych.

---

## ⌨️ Skróty Klawiszowe

| Skrót | Akcja |
|---|---|
| **`Ctrl + T`** | Otwórz nową kartę |
| **`Ctrl + W`** | Zamknij aktualną kartę |
| **`Ctrl + M`** | **Głębokie oczyszczenie RAM (Deep Clean)** |
| **`Ctrl + H`** | **Natychmiastowe uśpienie bieżącej karty** |
| **`Ctrl + Shift + E`** | **Otwórz / Zamknij Menedżer Procesów Flyx** |
| **`Ctrl + L`** | Zaznacz pasek adresu URL |
| **`F5`** | Odśwież stronę |
| **Środkowy klik myszy** na karcie | Szybkie zamknięcie karty |

---

## 📂 Jak Uruchomić?

1. Wystarczy uruchomić plik **`Uruchom_Flyx.bat`** lub wejść do katalogu `publish\` i dwukrotnie kliknąć **`FlyxBrowser.exe`**.
2. Aby skompilować ponownie ze źródeł:
   ```bash
   dotnet build -c Release
   ```

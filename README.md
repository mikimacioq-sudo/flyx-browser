# ⚡ Flyx Browser

> **Ultra-Lightweight Autonomous Web Browser for Linux & Windows**

Flyx Browser to specjalistyczna, nowoczesna przeglądarka internetowa stworzona z myślą o minimalnym zużyciu pamięci RAM oraz zaawansowanej kontroli otwartych procesów i kart.

---

## 🌟 Główne Funkcje

- **Wirtualizacja i Uśpienie Kart (Tab Hibernation)**: Nieaktywne karty w tle przechodzą w stan uśpienia, uwalniając pamięć do 0 MB. Po kliknięciu w kartę jej stan zostaje natychmiast przywrócony.
- **Domyślna wyszukiwarka DuckDuckGo Lite**: Wyszukiwanie oparte na lekkim HTML (0 kB JavaScript), co pozwala załadować wyniki w ułamku sekundy i zaoszczędzić dziesiątki megabajtów pamięci.
- **Flyx Shield**: Wbudowana ochrona na poziomie sieciowym, odcinająca ciężkie skrypty analityczne i elementy reklamowe przed alokacją pamięci.
- **Wbudowany Menedżer Zadań (`Ctrl + Shift + E`)**: Podgląd zużycia RAM i CPU per proces oraz karty, z możliwością uśpienia, oczyszczenia pamięci (Trim) lub zakończenia zawieszonego procesu.
- **Natywne oczyszczanie RAM (`Ctrl + M`)**: Błyskawiczne zwalnianie nieużywanych stron pamięci z powrotem do systemu operacyjnego.
- **Ochrona odtwarzania multimediów**: Karty odtwarzające dźwięk lub wideo w tle nie są automatycznie usypiane.

---

## 💻 Uruchomienie i Instalacja

### System Windows (10 / 11)

1. Uruchom plik `Uruchom_Flyx.bat` lub wyszukaj `Flyx Browser` w menu Start systemu Windows.
2. Aby skompilować projekt ze źródeł:
   ```bash
   dotnet publish -c Release -r win-x64 --self-contained false -o publish
   ```

### System Linux (Ubuntu, Debian, Fedora, Arch)

Flyx Browser zawiera natywną implementację opartą o silnik WebKitGTK:

1. Przejdź do katalogu `linux/` i uruchom instalator:
   ```bash
   cd linux
   chmod +x install.sh
   sudo ./install.sh
   ```
2. Po instalacji uruchom przeglądarkę poleceniem:
   ```bash
   flyx-browser
   ```

---

## ⌨️ Skróty Klawiszowe

| Skrót | Działanie |
|---|---|
| `Ctrl + T` | Nowa karta |
| `Ctrl + W` | Zamknięcie bieżącej karty |
| `Ctrl + M` | Błyskawiczne oczyszczenie pamięci RAM |
| `Ctrl + H` | Natychmiastowe uśpienie bieżącej karty |
| `Ctrl + Shift + E` | Otwórz / Zamknij Menedżer Zadań Flyx |
| `Ctrl + L` | Zaznacz pasek adresu URL |
| `F5` | Odświeżenie strony |

---

## 📂 Struktura Projektu

- `Assets/` - Logo i ikony aplikacji
- `Models/` - Modele kart, procesów i profili energetycznych
- `Services/` - Logika uśpienia, menedżera pamięci, zaporu Flyx Shield i nadzorcy procesów
- `Views/` - Strona startowa nowej karty (Speed Dial)
- `linux/` - Natywna implementacja dla systemów Linux (WebKitGTK, skrót .desktop, instalator)
- `MainWindow.xaml` / `MainWindow.xaml.cs` - Interfejs graficzny dla systemu Windows

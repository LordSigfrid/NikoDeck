// NikoDeck interface translations for the settings page's "Use the Bluetooth headset's microphone" phone mic option, its hint on Linux and the call filter. See docs/DEVELOPMENT.md for the locale checks.
// Loads after locale-zz-night.js and uses its deep merge (check-release.py parses the literal below).
window.PhoneBoxLocaleData = Object.assign(pbNightMerge(window.PhoneBoxLocaleData || {}, {
  "en": {
    "strings": {
      "s.phoneMic.bluetooth": "Use the Bluetooth headset's microphone",
      "s.phoneMic.bluetoothHint": "While the mic is on and not muted, the phone keeps a call link to the connected Bluetooth headset and records from its microphone. Meanwhile everything the headset plays, computer audio included, has call quality; mute the mic to get music quality back.",
      "s.phoneMic.hintLinux": "The phone's mic becomes a microphone called NikoDeck Mic, which apps can pick. It needs PipeWire, but no virtual cable, and your default microphone stays as it is. Set up checks for PipeWire, downloads scrcpy-server 5.0.1 from GitHub if it is missing, and turns the mic on. The phone must be connected through adb, over USB or Wi-Fi. It needs Android 11 or later. More options: Advanced › JSON (phoneMic).",
      "s.phoneMic.callFilter": "Use the phone's call filter",
      "s.phoneMic.callFilterHint": "Android's own filter for calls: less noise and echo. What it removes depends on the phone, and the voice can sound quieter or thinner."
    }
  },
  "tr": {
    "strings": {
      "s.phoneMic.bluetooth": "Bluetooth kulaklığın mikrofonunu kullan",
      "s.phoneMic.bluetoothHint": "Mikrofon açıkken ve sessizde değilken telefon bağlı Bluetooth kulaklıkla bir arama bağlantısı tutar ve onun mikrofonundan kayıt yapar. Bu sırada kulaklığın çaldığı her şey, bilgisayar sesi dahil, arama kalitesinde olur; müzik kalitesine dönmek için mikrofonu sessize alın.",
      "s.phoneMic.hintLinux": "Telefonun mikrofonu, uygulamaların seçebileceği NikoDeck Mic adlı bir mikrofon olur. PipeWire gerekir, sanal kablo gerekmez ve varsayılan mikrofonunuz değişmez. Kurulum PipeWire'ı denetler, eksikse GitHub'dan scrcpy-server 5.0.1'i indirir ve mikrofonu açar. Telefon adb üzerinden, USB veya Wi-Fi ile bağlı olmalıdır. Android 11 veya üstü gerekir. Diğer seçenekler: Gelişmiş › JSON (phoneMic).",
      "s.phoneMic.callFilter": "Telefonun arama filtresini kullan",
      "s.phoneMic.callFilterHint": "Android'in aramalar için kendi filtresi: daha az gürültü ve yankı. Neyi temizlediği telefona bağlıdır; ses daha kısık veya daha ince duyulabilir."
    }
  },
  "de": {
    "strings": {
      "s.phoneMic.bluetooth": "Mikrofon des Bluetooth-Headsets verwenden",
      "s.phoneMic.bluetoothHint": "Solange das Mikrofon an und nicht stummgeschaltet ist, hält das Telefon eine Anrufverbindung zum verbundenen Bluetooth-Headset und nimmt über dessen Mikrofon auf. Währenddessen klingt alles, was das Headset wiedergibt, auch der Computerton, wie ein Telefonat; schalten Sie das Mikrofon stumm, um wieder Musikqualität zu erhalten.",
      "s.phoneMic.hintLinux": "Das Mikrofon des Telefons wird zu einem Mikrofon namens NikoDeck Mic, das Apps auswählen können. Dafür ist PipeWire nötig, aber kein virtuelles Kabel, und dein Standardmikrofon bleibt unverändert. Die Einrichtung prüft PipeWire, lädt scrcpy-server 5.0.1 von GitHub, falls es fehlt, und schaltet das Mikrofon ein. Das Telefon muss über adb verbunden sein, per USB oder WLAN. Android 11 oder neuer ist nötig. Weitere Optionen: Erweitert › JSON (phoneMic).",
      "s.phoneMic.callFilter": "Anruffilter des Telefons verwenden",
      "s.phoneMic.callFilterHint": "Androids eigener Filter für Anrufe: weniger Rauschen und Echo. Was er entfernt, hängt vom Telefon ab, und die Stimme kann leiser oder dünner klingen."
    }
  },
  "fr": {
    "strings": {
      "s.phoneMic.bluetooth": "Utiliser le micro du casque Bluetooth",
      "s.phoneMic.bluetoothHint": "Tant que le micro est actif et non coupé, le téléphone garde une liaison d'appel avec le casque Bluetooth connecté et enregistre avec son micro. Pendant ce temps, tout ce que joue le casque, y compris le son de l'ordinateur, a une qualité d'appel ; coupez le micro pour retrouver la qualité musicale.",
      "s.phoneMic.hintLinux": "Le micro du téléphone devient un micro nommé NikoDeck Mic, que les applications peuvent choisir. Il faut PipeWire, mais pas de câble virtuel, et votre micro par défaut ne change pas. La configuration vérifie PipeWire, télécharge scrcpy-server 5.0.1 depuis GitHub s'il manque, puis active le micro. Le téléphone doit être connecté par adb, en USB ou en Wi-Fi. Android 11 ou plus récent est nécessaire. Autres options : Avancé › JSON (phoneMic).",
      "s.phoneMic.callFilter": "Utiliser le filtre d'appel du téléphone",
      "s.phoneMic.callFilterHint": "Le filtre d'Android pour les appels : moins de bruit et d'écho. Ce qu'il supprime dépend du téléphone, et la voix peut sembler plus faible ou plus fine."
    }
  },
  "es": {
    "strings": {
      "s.phoneMic.bluetooth": "Usar el micrófono de los auriculares Bluetooth",
      "s.phoneMic.bluetoothHint": "Mientras el micrófono está activo y sin silenciar, el teléfono mantiene un enlace de llamada con los auriculares Bluetooth conectados y graba con su micrófono. Mientras tanto, todo lo que suena en los auriculares, incluido el audio del equipo, tiene calidad de llamada; silencia el micrófono para recuperar la calidad de música.",
      "s.phoneMic.hintLinux": "El micrófono del teléfono pasa a ser un micrófono llamado NikoDeck Mic, que las aplicaciones pueden elegir. Necesita PipeWire, pero ningún cable virtual, y tu micrófono predeterminado no cambia. La configuración comprueba PipeWire, descarga scrcpy-server 5.0.1 de GitHub si falta y activa el micrófono. El teléfono debe estar conectado mediante adb, por USB o Wi-Fi. Necesita Android 11 o posterior. Más opciones: Avanzado › JSON (phoneMic).",
      "s.phoneMic.callFilter": "Usar el filtro de llamadas del teléfono",
      "s.phoneMic.callFilterHint": "El filtro propio de Android para llamadas: menos ruido y eco. Lo que elimina depende del teléfono, y la voz puede sonar más baja o más fina."
    }
  },
  "it": {
    "strings": {
      "s.phoneMic.bluetooth": "Usa il microfono delle cuffie Bluetooth",
      "s.phoneMic.bluetoothHint": "Finché il microfono è attivo e non silenziato, il telefono mantiene un collegamento di chiamata con le cuffie Bluetooth connesse e registra dal loro microfono. Nel frattempo tutto ciò che le cuffie riproducono, compreso l'audio del computer, ha qualità da chiamata; silenzia il microfono per riavere la qualità musicale.",
      "s.phoneMic.hintLinux": "Il microfono del telefono diventa un microfono chiamato NikoDeck Mic, che le app possono scegliere. Serve PipeWire, ma nessun cavo virtuale, e il microfono predefinito non cambia. La configurazione controlla PipeWire, scarica scrcpy-server 5.0.1 da GitHub se manca e attiva il microfono. Il telefono deve essere collegato tramite adb, via USB o Wi-Fi. Serve Android 11 o successivo. Altre opzioni: Avanzate › JSON (phoneMic).",
      "s.phoneMic.callFilter": "Usa il filtro chiamate del telefono",
      "s.phoneMic.callFilterHint": "Il filtro di Android per le chiamate: meno rumore ed eco. Ciò che elimina dipende dal telefono e la voce può risultare più bassa o più sottile."
    }
  },
  "pt": {
    "strings": {
      "s.phoneMic.bluetooth": "Usar o microfone dos auscultadores Bluetooth",
      "s.phoneMic.bluetoothHint": "Enquanto o microfone está ligado e sem som cortado, o telemóvel mantém uma ligação de chamada com os auscultadores Bluetooth ligados e grava a partir do microfone deles. Entretanto, tudo o que os auscultadores reproduzem, incluindo o áudio do computador, tem qualidade de chamada; corte o som do microfone para voltar à qualidade de música.",
      "s.phoneMic.hintLinux": "O microfone do telemóvel passa a ser um microfone chamado NikoDeck Mic, que as aplicações podem escolher. Precisa do PipeWire, mas não de um cabo virtual, e o seu microfone predefinido não muda. A configuração verifica o PipeWire, transfere o scrcpy-server 5.0.1 do GitHub se faltar e liga o microfone. O telemóvel tem de estar ligado através do adb, por USB ou Wi-Fi. Precisa do Android 11 ou posterior. Mais opções: Avançado › JSON (phoneMic).",
      "s.phoneMic.callFilter": "Usar o filtro de chamadas do telemóvel",
      "s.phoneMic.callFilterHint": "O filtro do próprio Android para chamadas: menos ruído e eco. O que remove depende do telemóvel, e a voz pode soar mais baixa ou mais fina."
    }
  },
  "pt-BR": {
    "strings": {
      "s.phoneMic.bluetooth": "Usar o microfone do fone Bluetooth",
      "s.phoneMic.bluetoothHint": "Enquanto o microfone está ligado e sem mudo, o celular mantém uma conexão de chamada com o fone Bluetooth conectado e grava pelo microfone dele. Enquanto isso, tudo o que o fone toca, incluindo o áudio do computador, fica com qualidade de chamada; coloque o microfone no mudo para voltar à qualidade de música.",
      "s.phoneMic.hintLinux": "O microfone do celular vira um microfone chamado NikoDeck Mic, que os aplicativos podem escolher. Precisa do PipeWire, mas não de um cabo virtual, e seu microfone padrão não muda. A configuração verifica o PipeWire, baixa o scrcpy-server 5.0.1 do GitHub se faltar e liga o microfone. O celular precisa estar conectado pelo adb, por USB ou Wi-Fi. Precisa do Android 11 ou mais recente. Mais opções: Avançado › JSON (phoneMic).",
      "s.phoneMic.callFilter": "Usar o filtro de chamadas do celular",
      "s.phoneMic.callFilterHint": "O filtro do próprio Android para chamadas: menos ruído e eco. O que ele remove depende do celular, e a voz pode soar mais baixa ou mais fina."
    }
  },
  "ro": {
    "strings": {
      "s.phoneMic.bluetooth": "Folosește microfonul căștilor Bluetooth",
      "s.phoneMic.bluetoothHint": "Cât timp microfonul este pornit și nu e pe mut, telefonul ține o legătură de apel cu căștile Bluetooth conectate și înregistrează din microfonul lor. Între timp, tot ce redau căștile, inclusiv sunetul computerului, are calitate de apel; pune microfonul pe mut ca să revină calitatea muzicii.",
      "s.phoneMic.hintLinux": "Microfonul telefonului devine un microfon numit NikoDeck Mic, pe care aplicațiile îl pot alege. Are nevoie de PipeWire, dar nu de un cablu virtual, iar microfonul implicit rămâne neschimbat. Configurarea verifică PipeWire, descarcă scrcpy-server 5.0.1 de pe GitHub dacă lipsește și pornește microfonul. Telefonul trebuie conectat prin adb, pe USB sau Wi-Fi. Are nevoie de Android 11 sau mai nou. Mai multe opțiuni: Avansat › JSON (phoneMic).",
      "s.phoneMic.callFilter": "Folosește filtrul de apel al telefonului",
      "s.phoneMic.callFilterHint": "Filtrul propriu al Android pentru apeluri: mai puțin zgomot și ecou. Ce elimină depinde de telefon, iar vocea poate suna mai încet sau mai subțire."
    }
  },
  "nl": {
    "strings": {
      "s.phoneMic.bluetooth": "Microfoon van de Bluetooth-headset gebruiken",
      "s.phoneMic.bluetoothHint": "Zolang de microfoon aan staat en niet gedempt is, houdt de telefoon een gespreksverbinding met de verbonden Bluetooth-headset en neemt op via de microfoon daarvan. Ondertussen klinkt alles wat de headset afspeelt, ook het computergeluid, als een telefoongesprek; demp de microfoon om de muziekkwaliteit terug te krijgen.",
      "s.phoneMic.hintLinux": "De microfoon van de telefoon wordt een microfoon met de naam NikoDeck Mic, die apps kunnen kiezen. PipeWire is nodig, een virtuele kabel niet, en je standaardmicrofoon blijft zoals hij is. Instellen controleert PipeWire, downloadt scrcpy-server 5.0.1 van GitHub als het ontbreekt en zet de microfoon aan. De telefoon moet via adb verbonden zijn, met USB of wifi. Android 11 of nieuwer is nodig. Meer opties: Geavanceerd › JSON (phoneMic).",
      "s.phoneMic.callFilter": "Belfilter van de telefoon gebruiken",
      "s.phoneMic.callFilterHint": "Het eigen filter van Android voor gesprekken: minder ruis en echo. Wat het weghaalt hangt van de telefoon af, en de stem kan zachter of dunner klinken."
    }
  },
  "pl": {
    "strings": {
      "s.phoneMic.bluetooth": "Używaj mikrofonu słuchawek Bluetooth",
      "s.phoneMic.bluetoothHint": "Gdy mikrofon jest włączony i niewyciszony, telefon utrzymuje połączenie rozmowy z podłączonymi słuchawkami Bluetooth i nagrywa z ich mikrofonu. W tym czasie wszystko, co odtwarzają słuchawki, także dźwięk komputera, ma jakość rozmowy telefonicznej; wycisz mikrofon, aby wrócić do jakości muzyki.",
      "s.phoneMic.hintLinux": "Mikrofon telefonu staje się mikrofonem o nazwie NikoDeck Mic, który aplikacje mogą wybrać. Potrzebny jest PipeWire, ale nie wirtualny kabel, a domyślny mikrofon się nie zmienia. Konfiguracja sprawdza PipeWire, pobiera scrcpy-server 5.0.1 z GitHuba, jeśli go brakuje, i włącza mikrofon. Telefon musi być połączony przez adb, po USB lub Wi-Fi. Potrzebny jest Android 11 lub nowszy. Więcej opcji: Zaawansowane › JSON (phoneMic).",
      "s.phoneMic.callFilter": "Używaj filtra rozmów telefonu",
      "s.phoneMic.callFilterHint": "Własny filtr Androida do rozmów: mniej szumu i echa. To, co usuwa, zależy od telefonu, a głos może brzmieć ciszej lub cieniej."
    }
  },
  "ru": {
    "strings": {
      "s.phoneMic.bluetooth": "Использовать микрофон Bluetooth-гарнитуры",
      "s.phoneMic.bluetoothHint": "Пока микрофон включён и не приглушён, телефон держит с подключённой Bluetooth-гарнитурой соединение как при звонке и записывает с её микрофона. В это время всё, что играет гарнитура, включая звук компьютера, звучит с качеством звонка; приглушите микрофон, чтобы вернуть качество музыки.",
      "s.phoneMic.hintLinux": "Микрофон телефона становится микрофоном NikoDeck Mic, который могут выбрать приложения. Нужен PipeWire, но не виртуальный кабель, а микрофон по умолчанию не меняется. Настройка проверяет PipeWire, скачивает scrcpy-server 5.0.1 с GitHub, если его нет, и включает микрофон. Телефон должен быть подключён через adb, по USB или Wi-Fi. Нужен Android 11 или новее. Другие параметры: Дополнительно › JSON (phoneMic).",
      "s.phoneMic.callFilter": "Использовать фильтр звонков телефона",
      "s.phoneMic.callFilterHint": "Собственный фильтр Android для звонков: меньше шума и эха. Что он убирает, зависит от телефона, а голос может звучать тише или тоньше."
    }
  },
  "el": {
    "strings": {
      "s.phoneMic.bluetooth": "Χρήση του μικροφώνου των ακουστικών Bluetooth",
      "s.phoneMic.bluetoothHint": "Όσο το μικρόφωνο είναι ενεργό και όχι σε σίγαση, το τηλέφωνο κρατά σύνδεση κλήσης με τα συνδεδεμένα ακουστικά Bluetooth και ηχογραφεί από το μικρόφωνό τους. Στο μεταξύ ό,τι παίζουν τα ακουστικά, μαζί και ο ήχος του υπολογιστή, έχει ποιότητα κλήσης· βάλε το μικρόφωνο σε σίγαση για να επιστρέψει η ποιότητα μουσικής.",
      "s.phoneMic.hintLinux": "Το μικρόφωνο του τηλεφώνου γίνεται ένα μικρόφωνο με το όνομα NikoDeck Mic, που μπορούν να επιλέξουν οι εφαρμογές. Χρειάζεται το PipeWire, αλλά όχι εικονικό καλώδιο, και το προεπιλεγμένο μικρόφωνό σας δεν αλλάζει. Η ρύθμιση ελέγχει το PipeWire, κατεβάζει το scrcpy-server 5.0.1 από το GitHub αν λείπει και ενεργοποιεί το μικρόφωνο. Το τηλέφωνο πρέπει να είναι συνδεδεμένο μέσω adb, με USB ή Wi-Fi. Χρειάζεται Android 11 ή νεότερο. Περισσότερες επιλογές: Για προχωρημένους › JSON (phoneMic).",
      "s.phoneMic.callFilter": "Χρήση του φίλτρου κλήσεων του τηλεφώνου",
      "s.phoneMic.callFilterHint": "Το φίλτρο του Android για κλήσεις: λιγότερος θόρυβος και ηχώ. Το τι αφαιρεί εξαρτάται από το τηλέφωνο και η φωνή μπορεί να ακούγεται πιο σιγανή ή πιο λεπτή."
    }
  },
  "vi": {
    "strings": {
      "s.phoneMic.bluetooth": "Dùng micrô của tai nghe Bluetooth",
      "s.phoneMic.bluetoothHint": "Khi micrô đang bật và không bị tắt tiếng, điện thoại giữ kết nối cuộc gọi với tai nghe Bluetooth đang kết nối và thu âm từ micrô của tai nghe. Trong lúc đó mọi âm thanh tai nghe phát, kể cả âm thanh máy tính, có chất lượng cuộc gọi; tắt tiếng micrô để lấy lại chất lượng nhạc.",
      "s.phoneMic.hintLinux": "Micrô của điện thoại trở thành một micrô có tên NikoDeck Mic mà các ứng dụng có thể chọn. Cần có PipeWire nhưng không cần cáp ảo, và micrô mặc định của bạn không thay đổi. Bước thiết lập kiểm tra PipeWire, tải scrcpy-server 5.0.1 từ GitHub nếu còn thiếu rồi bật micrô. Điện thoại phải được kết nối qua adb, bằng USB hoặc Wi-Fi. Cần Android 11 trở lên. Tùy chọn khác: Nâng cao › JSON (phoneMic).",
      "s.phoneMic.callFilter": "Dùng bộ lọc cuộc gọi của điện thoại",
      "s.phoneMic.callFilterHint": "Bộ lọc của chính Android cho cuộc gọi: bớt tiếng ồn và tiếng vọng. Lọc được gì tùy vào điện thoại, và giọng nói có thể nhỏ hơn hoặc mỏng hơn."
    }
  },
  "zh": {
    "strings": {
      "s.phoneMic.bluetooth": "使用蓝牙耳机的麦克风",
      "s.phoneMic.bluetoothHint": "麦克风开启且未静音时，手机会与已连接的蓝牙耳机保持通话连接，并用耳机的麦克风录音。在此期间，耳机播放的所有声音（包括电脑音频）都是通话音质；将麦克风静音即可恢复音乐音质。",
      "s.phoneMic.hintLinux": "手机的麦克风会成为名为 NikoDeck Mic 的麦克风，供应用选择。它需要 PipeWire，但不需要虚拟声卡，您的默认麦克风保持不变。设置过程会检查 PipeWire，在缺少时从 GitHub 下载 scrcpy-server 5.0.1，然后打开麦克风。手机必须通过 adb 连接（USB 或 Wi-Fi）。需要 Android 11 或更高版本。更多选项：高级 › JSON (phoneMic)。",
      "s.phoneMic.callFilter": "使用手机的通话滤波",
      "s.phoneMic.callFilterHint": "Android 自带的通话滤波：减少噪音和回声。能滤除什么取决于手机，人声可能会变小或变薄。"
    }
  },
  "ja": {
    "strings": {
      "s.phoneMic.bluetooth": "Bluetooth ヘッドセットのマイクを使う",
      "s.phoneMic.bluetoothHint": "マイクがオンでミュートされていない間、スマホは接続中の Bluetooth ヘッドセットと通話用の接続を保ち、そのマイクで録音します。その間ヘッドセットで再生される音はパソコンの音も含めて通話品質になります。音楽の音質に戻すにはマイクをミュートしてください。",
      "s.phoneMic.hintLinux": "スマホのマイクが NikoDeck Mic という名前のマイクになり、アプリで選べるようになります。PipeWire が必要ですが、仮想ケーブルは不要で、既定のマイクは変わりません。セットアップでは PipeWire を確認し、なければ scrcpy-server 5.0.1 を GitHub からダウンロードして、マイクをオンにします。スマホは adb（USB または Wi-Fi）で接続してください。Android 11 以降が必要です。その他のオプション: 詳細 › JSON (phoneMic)。",
      "s.phoneMic.callFilter": "スマホの通話用フィルターを使う",
      "s.phoneMic.callFilterHint": "Android に備わっている通話用フィルターで、雑音とエコーを減らします。効果はスマホによって異なり、声が小さく、または細く聞こえることがあります。"
    }
  },
  "ko": {
    "strings": {
      "s.phoneMic.bluetooth": "블루투스 이어폰의 마이크 사용",
      "s.phoneMic.bluetoothHint": "마이크가 켜져 있고 음소거가 아닌 동안 핸드폰이 연결된 블루투스 이어폰과 통화 연결을 유지하며 이어폰 마이크로 녹음합니다. 그동안 이어폰에서 나오는 소리는 컴퓨터 오디오를 포함해 모두 통화 음질이 됩니다. 마이크를 음소거하면 음악 음질로 돌아옵니다.",
      "s.phoneMic.hintLinux": "핸드폰 마이크가 앱에서 선택할 수 있는 NikoDeck Mic이라는 마이크가 됩니다. PipeWire가 필요하지만 가상 케이블은 필요 없으며, 기본 마이크는 그대로입니다. 설정을 누르면 PipeWire를 확인하고, scrcpy-server 5.0.1이 없으면 GitHub에서 내려받은 뒤 마이크를 켭니다. 핸드폰은 adb(USB 또는 Wi-Fi)로 연결되어 있어야 합니다. Android 11 이상이 필요합니다. 추가 옵션: 고급 › JSON (phoneMic).",
      "s.phoneMic.callFilter": "핸드폰의 통화 필터 사용",
      "s.phoneMic.callFilterHint": "Android의 자체 통화 필터로 소음과 에코를 줄입니다. 무엇이 제거되는지는 핸드폰에 따라 다르며, 목소리가 더 작거나 얇게 들릴 수 있습니다."
    }
  },
  "id": {
    "strings": {
      "s.phoneMic.bluetooth": "Gunakan mikrofon headset Bluetooth",
      "s.phoneMic.bluetoothHint": "Selama mikrofon menyala dan tidak dibisukan, ponsel menjaga sambungan panggilan dengan headset Bluetooth yang terhubung dan merekam dari mikrofonnya. Sementara itu semua yang diputar headset, termasuk audio komputer, berkualitas panggilan; bisukan mikrofon untuk mendapatkan kembali kualitas musik.",
      "s.phoneMic.hintLinux": "Mikrofon ponsel menjadi mikrofon bernama NikoDeck Mic yang bisa dipilih aplikasi. Ini memerlukan PipeWire, tetapi tidak memerlukan kabel virtual, dan mikrofon default Anda tidak berubah. Penyiapan memeriksa PipeWire, mengunduh scrcpy-server 5.0.1 dari GitHub jika belum ada, lalu menyalakan mikrofon. Ponsel harus terhubung lewat adb, dengan USB atau Wi-Fi. Diperlukan Android 11 atau yang lebih baru. Opsi lain: Lanjutan › JSON (phoneMic).",
      "s.phoneMic.callFilter": "Gunakan filter panggilan ponsel",
      "s.phoneMic.callFilterHint": "Filter bawaan Android untuk panggilan: lebih sedikit bising dan gema. Apa yang dihilangkan tergantung ponselnya, dan suara bisa terdengar lebih pelan atau lebih tipis."
    }
  },
  "th": {
    "strings": {
      "s.phoneMic.bluetooth": "ใช้ไมโครโฟนของหูฟังบลูทูธ",
      "s.phoneMic.bluetoothHint": "ขณะที่ไมค์เปิดอยู่และไม่ได้ปิดเสียง โทรศัพท์จะคงการเชื่อมต่อแบบโทรกับหูฟังบลูทูธที่เชื่อมต่ออยู่และบันทึกเสียงจากไมโครโฟนของหูฟัง ระหว่างนั้นทุกเสียงที่หูฟังเล่น รวมถึงเสียงจากคอมพิวเตอร์ จะมีคุณภาพเท่าการโทร ปิดเสียงไมค์เพื่อกลับไปใช้คุณภาพเสียงเพลง",
      "s.phoneMic.hintLinux": "ไมค์ของโทรศัพท์จะกลายเป็นไมโครโฟนชื่อ NikoDeck Mic ที่แอปเลือกใช้ได้ ต้องมี PipeWire แต่ไม่ต้องใช้สายเสมือน และไมโครโฟนเริ่มต้นของคุณไม่เปลี่ยน การตั้งค่าจะตรวจสอบ PipeWire ดาวน์โหลด scrcpy-server 5.0.1 จาก GitHub หากยังไม่มี แล้วเปิดไมค์ โทรศัพท์ต้องเชื่อมต่อผ่าน adb ทาง USB หรือ Wi-Fi ต้องใช้ Android 11 ขึ้นไป ตัวเลือกเพิ่มเติม: ขั้นสูง › JSON (phoneMic)",
      "s.phoneMic.callFilter": "ใช้ตัวกรองเสียงสนทนาของโทรศัพท์",
      "s.phoneMic.callFilterHint": "ตัวกรองของ Android เองสำหรับการโทร: ลดเสียงรบกวนและเสียงสะท้อน สิ่งที่กรองออกขึ้นอยู่กับโทรศัพท์ และเสียงพูดอาจเบาลงหรือบางลง"
    }
  },
  "uk": {
    "strings": {
      "s.phoneMic.bluetooth": "Використовувати мікрофон Bluetooth-гарнітури",
      "s.phoneMic.bluetoothHint": "Поки мікрофон увімкнений і не вимкнений звук, телефон тримає з підключеною Bluetooth-гарнітурою з’єднання як під час дзвінка й записує з її мікрофона. У цей час усе, що грає гарнітура, зокрема звук комп’ютера, має якість дзвінка; вимкніть звук мікрофона, щоб повернути якість музики.",
      "s.phoneMic.hintLinux": "Мікрофон телефона стає мікрофоном NikoDeck Mic, який можуть вибрати програми. Потрібен PipeWire, але не віртуальний кабель, а типовий мікрофон не змінюється. Налаштування перевіряє PipeWire, завантажує scrcpy-server 5.0.1 з GitHub, якщо його немає, і вмикає мікрофон. Телефон має бути підключений через adb, по USB або Wi-Fi. Потрібен Android 11 або новіший. Інші параметри: Додатково › JSON (phoneMic).",
      "s.phoneMic.callFilter": "Використовувати фільтр дзвінків телефона",
      "s.phoneMic.callFilterHint": "Власний фільтр Android для дзвінків: менше шуму та відлуння. Що він прибирає, залежить від телефона, а голос може звучати тихіше або тонше."
    }
  },
  "hi": {
    "strings": {
      "s.phoneMic.bluetooth": "ब्लूटूथ हेडसेट का माइक्रोफ़ोन इस्तेमाल करें",
      "s.phoneMic.bluetoothHint": "जब तक माइक चालू है और म्यूट नहीं है, फ़ोन जुड़े हुए ब्लूटूथ हेडसेट से कॉल वाला कनेक्शन बनाए रखता है और उसके माइक्रोफ़ोन से रिकॉर्ड करता है। इस दौरान हेडसेट पर चलने वाली हर आवाज़, कंप्यूटर की आवाज़ भी, कॉल जैसी क्वालिटी में होती है; संगीत की क्वालिटी वापस पाने के लिए माइक म्यूट करें।",
      "s.phoneMic.hintLinux": "फ़ोन का माइक NikoDeck Mic नाम का माइक्रोफ़ोन बन जाता है, जिसे ऐप चुन सकते हैं। इसके लिए PipeWire चाहिए, पर वर्चुअल केबल नहीं, और आपका डिफ़ॉल्ट माइक्रोफ़ोन वही रहता है। सेट अप PipeWire की जाँच करता है, scrcpy-server 5.0.1 न हो तो उसे GitHub से डाउनलोड करता है और माइक चालू करता है। फ़ोन adb के ज़रिए, USB या Wi-Fi से जुड़ा होना चाहिए। Android 11 या उसके बाद का वर्शन चाहिए। और विकल्प: उन्नत › JSON (phoneMic)।",
      "s.phoneMic.callFilter": "फ़ोन का कॉल फ़िल्टर इस्तेमाल करें",
      "s.phoneMic.callFilterHint": "कॉल के लिए Android का अपना फ़िल्टर: कम शोर और गूंज। यह क्या हटाता है, यह फ़ोन पर निर्भर करता है, और आवाज़ धीमी या पतली लग सकती है।"
    }
  },
  "cs": {
    "strings": {
      "s.phoneMic.bluetooth": "Používat mikrofon Bluetooth sluchátek",
      "s.phoneMic.bluetoothHint": "Dokud je mikrofon zapnutý a neztlumený, telefon drží s připojenými Bluetooth sluchátky hovorové spojení a nahrává z jejich mikrofonu. Mezitím má vše, co sluchátka přehrávají, včetně zvuku počítače, kvalitu hovoru; ztlumte mikrofon, aby se vrátila kvalita hudby.",
      "s.phoneMic.hintLinux": "Z mikrofonu telefonu se stane mikrofon s názvem NikoDeck Mic, který si aplikace mohou vybrat. Potřebuje PipeWire, ale žádný virtuální kabel, a výchozí mikrofon zůstává beze změny. Nastavení zkontroluje PipeWire, stáhne scrcpy-server 5.0.1 z GitHubu, pokud chybí, a zapne mikrofon. Telefon musí být připojen přes adb, po USB nebo Wi-Fi. Je potřeba Android 11 nebo novější. Další možnosti: Pokročilé › JSON (phoneMic).",
      "s.phoneMic.callFilter": "Používat filtr hovorů telefonu",
      "s.phoneMic.callFilterHint": "Vlastní filtr Androidu pro hovory: méně šumu a ozvěny. Co odstraní, závisí na telefonu a hlas může znít tišeji nebo tenčeji."
    }
  },
  "ar": {
    "strings": {
      "s.phoneMic.bluetooth": "استخدام ميكروفون سماعة البلوتوث",
      "s.phoneMic.bluetoothHint": "ما دام الميكروفون مشغلًا وغير مكتوم، يبقي الهاتف اتصالًا كاتصال المكالمة مع سماعة البلوتوث المتصلة ويسجّل من ميكروفونها. في أثناء ذلك يكون كل ما تشغّله السماعة، بما فيه صوت الحاسوب، بجودة المكالمة؛ اكتم الميكروفون لاستعادة جودة الموسيقى.",
      "s.phoneMic.hintLinux": "يصبح ميكروفون الهاتف ميكروفونًا باسم NikoDeck Mic يمكن للتطبيقات اختياره. يحتاج إلى PipeWire دون كابل افتراضي، ويبقى ميكروفونك الافتراضي كما هو. يتحقق الإعداد من PipeWire، وينزّل scrcpy-server 5.0.1 من GitHub إن لم يكن موجودًا، ثم يشغّل الميكروفون. يجب أن يكون الهاتف متصلًا عبر adb، بواسطة USB أو Wi-Fi. يلزم Android 11 أو أحدث. خيارات أخرى: متقدم › JSON (phoneMic).",
      "s.phoneMic.callFilter": "استخدام مرشح المكالمات في الهاتف",
      "s.phoneMic.callFilterHint": "مرشح أندرويد الخاص بالمكالمات: ضوضاء وصدى أقل. ما يزيله يعتمد على الهاتف، وقد يبدو الصوت أخفض أو أرق."
    }
  },
  "zh-Hant": {
    "strings": {
      "s.phoneMic.bluetooth": "使用藍牙耳機的麥克風",
      "s.phoneMic.bluetoothHint": "麥克風開啟且未靜音時，手機會與已連線的藍牙耳機保持通話連線，並以耳機的麥克風錄音。在此期間，耳機播放的所有聲音（包括電腦音訊）都是通話音質；將麥克風靜音即可恢復音樂音質。",
      "s.phoneMic.hintLinux": "手機的麥克風會成為名為 NikoDeck Mic 的麥克風，供應用程式選擇。它需要 PipeWire，但不需要虛擬音源線，您的預設麥克風維持不變。設定過程會檢查 PipeWire，在缺少時從 GitHub 下載 scrcpy-server 5.0.1，然後開啟麥克風。手機必須透過 adb 連接（USB 或 Wi-Fi）。需要 Android 11 以上版本。更多選項：進階 › JSON (phoneMic)。",
      "s.phoneMic.callFilter": "使用手機的通話濾波",
      "s.phoneMic.callFilterHint": "Android 內建的通話濾波：減少噪音與回音。能濾除什麼取決於手機，人聲可能會變小或變薄。"
    }
  },
  "fa": {
    "strings": {
      "s.phoneMic.bluetooth": "استفاده از میکروفون هدست بلوتوث",
      "s.phoneMic.bluetoothHint": "تا وقتی میکروفون روشن است و بی‌صدا نیست، گوشی با هدست بلوتوث وصل‌شده اتصالی مانند تماس نگه می‌دارد و از میکروفون آن ضبط می‌کند. در این مدت هر صدایی که هدست پخش می‌کند، از جمله صدای رایانه، کیفیت تماس دارد؛ برای برگشتن کیفیت موسیقی، میکروفون را بی‌صدا کنید.",
      "s.phoneMic.hintLinux": "میکروفون گوشی به میکروفونی به نام NikoDeck Mic تبدیل می‌شود که برنامه‌ها می‌توانند آن را انتخاب کنند. به PipeWire نیاز دارد، اما نه به کابل مجازی، و میکروفون پیش‌فرض شما تغییر نمی‌کند. راه‌اندازی PipeWire را بررسی می‌کند، اگر scrcpy-server 5.0.1 نباشد آن را از GitHub دانلود می‌کند و میکروفون را روشن می‌کند. گوشی باید از راه adb، با USB یا Wi-Fi وصل باشد. به Android 11 یا بالاتر نیاز دارد. گزینه‌های بیشتر: پیشرفته › JSON (phoneMic).",
      "s.phoneMic.callFilter": "استفاده از فیلتر تماس گوشی",
      "s.phoneMic.callFilterHint": "فیلتر خود اندروید برای تماس‌ها: نویز و پژواک کمتر. اینکه چه چیزی را حذف می‌کند به گوشی بستگی دارد و صدا ممکن است آرام‌تر یا نازک‌تر شنیده شود."
    }
  }
}));

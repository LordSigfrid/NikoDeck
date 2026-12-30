# Written by packaging/homebrew/make-cask.py for every release.
cask "phonebox" do
  arch arm: "arm64", intel: "x64"

  version "0.13.8"
  sha256 arm:   "e6a80b51510af9430a16655dc1272541611bc1b312799cff8b4297104fdea463",
         intel: "c3671142e7163934a0de757dae91816f7d996b1382251ce807766e78f247f66a"

  url "https://github.com/LordSigfrid/NikoDeck/releases/download/v#{version}/NikoDeck-#{version}-osx-#{arch}.dmg"
  name "NikoDeck"
  desc "Desk panel for this computer on an old Android phone"
  homepage "https://github.com/LordSigfrid/NikoDeck"

  auto_updates true
  depends_on macos: :monterey

  app "NikoDeck.app"

  uninstall launchctl: "com.lordsigfrid.nikodeck.app",
            quit:      "com.lordsigfrid.nikodeck.agent"

  zap trash: "~/Library/Application Support/NikoDeck"

  caveats <<~EOS
    NikoDeck is not notarized by Apple, so macOS blocks its first start.
    Open it once, then allow it in System Settings > Privacy & Security > Open Anyway.

    It lives in the menu bar; its settings are at http://127.0.0.1:8765.
    Putting the app on the phone over USB needs adb:
      brew install --cask android-platform-tools
  EOS
end

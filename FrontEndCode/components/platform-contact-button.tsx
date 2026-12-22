"use client";

import { useState } from "react";
import { Clock, Globe, Headset, Mail, MapPin, MessageCircle, Phone } from "lucide-react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { useIsSuperAdmin } from "@/hooks/use-auth-permissions";
import { uploadFile } from "@/lib/services/file-service";
import { getPlatformContact, savePlatformContact, type PlatformContact } from "@/lib/services/platform-contact-service";
import { PLATFORM_CONTACT_SAVED, whatsAppLink } from "@/lib/whatsapp";

const EMPTY: PlatformContact = {
  name: "",
  logoUrl: null,
  phone: null,
  secondPhone: null,
  whatsApp: null,
  email: null,
  website: null,
  address: null,
  workHours: null,
};

type TextField = Exclude<keyof PlatformContact, "logoUrl">;

const FIELDS: { key: TextField; label: string; placeholder?: string }[] = [
  { key: "name", label: "Ad" },
  { key: "phone", label: "Telefon", placeholder: "+994 50 000 00 00" },
  { key: "secondPhone", label: "İkinci telefon" },
  { key: "whatsApp", label: "WhatsApp", placeholder: "+994 50 000 00 00" },
  { key: "email", label: "E-poçt" },
  { key: "website", label: "Sayt", placeholder: "https://…" },
  { key: "address", label: "Ünvan" },
  { key: "workHours", label: "İş saatları", placeholder: "B.e – Şənbə, 09:00–18:00" },
];

const dial = (phone: string) => `tel:${phone.replace(/[^0-9+]/g, "")}`;

const rowClass = "flex items-center gap-3 rounded-md border p-3 text-sm";
const linkClass = `${rowClass} transition-colors hover:bg-muted`;

/** The "contact us" icon of the admin panel: our logo and ways to reach us; the SuperAdmin edits them here. */
export function PlatformContactButton() {
  const isSuperAdmin = useIsSuperAdmin();
  const [open, setOpen] = useState(false);
  const [loading, setLoading] = useState(false);
  const [failed, setFailed] = useState(false);
  const [contact, setContact] = useState<PlatformContact | null>(null);
  const [form, setForm] = useState<PlatformContact | null>(null);
  const [busy, setBusy] = useState(false);

  // The window stays open after saving and after giving up an edit, so it says itself when text would be lost.
  const unsaved = form !== null && JSON.stringify(form) !== JSON.stringify({ ...EMPTY, ...contact });

  const show = async () => {
    setOpen(true);
    setForm(null);
    setFailed(false);
    setLoading(true);
    try {
      setContact(await getPlatformContact());
    } catch (e) {
      setFailed(true);
      toast.error(e instanceof Error ? e.message : "Əlaqə məlumatları yüklənmədi.");
    } finally {
      setLoading(false);
    }
  };

  const upload = async (file: File) => {
    setBusy(true);
    try {
      const url = await uploadFile(file);
      setForm((f) => (f ? { ...f, logoUrl: url } : f));
    } catch (e) {
      toast.error(e instanceof Error ? e.message : "Loqo yüklənmədi.");
    } finally {
      setBusy(false);
    }
  };

  const save = async () => {
    if (!form) return;
    if (!form.name.trim()) {
      toast.error("Ad yazın.");
      return;
    }
    setBusy(true);
    try {
      setContact(await savePlatformContact(form));
      setForm(null);
      window.dispatchEvent(new Event(PLATFORM_CONTACT_SAVED));
      toast.success("Yadda saxlanıldı.");
    } catch (e) {
      toast.error(e instanceof Error ? e.message : "Yadda saxlanılmadı.");
    } finally {
      setBusy(false);
    }
  };

  return (
    <>
      <Button variant="outline" size="icon" className="rounded-full" title="Bizimlə əlaqə" aria-label="Bizimlə əlaqə" onClick={() => void show()}>
        <Headset className="size-5" />
      </Button>
      <Dialog open={open} onOpenChange={setOpen}>
        <DialogContent className="max-h-[90vh] overflow-y-auto sm:max-w-md" unsaved={unsaved}>
          <DialogHeader>
            <DialogTitle>Bizimlə əlaqə</DialogTitle>
            <DialogDescription>Sualınız və ya probleminiz olanda bizə yazın və ya zəng edin.</DialogDescription>
          </DialogHeader>

          {loading ? (
            <p className="py-6 text-center text-sm text-muted-foreground">Yüklənir…</p>
          ) : form ? (
            <div className="space-y-3">
              <div>
                <Label htmlFor="contact-logo">Loqo (JPG, PNG, WEBP, SVG)</Label>
                <div className="mt-1 flex items-center gap-3">
                  {form.logoUrl && <img src={form.logoUrl} alt="Loqo" className="h-12 w-12 rounded object-contain" />}
                  <Input
                    id="contact-logo"
                    type="file"
                    accept="image/jpeg,image/png,image/webp,image/svg+xml"
                    disabled={busy}
                    onChange={(e) => {
                      const file = e.target.files?.[0];
                      if (file) void upload(file);
                    }}
                  />
                  {form.logoUrl && (
                    <Button variant="ghost" size="sm" onClick={() => setForm({ ...form, logoUrl: null })}>
                      Sil
                    </Button>
                  )}
                </div>
              </div>
              {FIELDS.map((f) => (
                <div key={f.key}>
                  <Label htmlFor={`contact-${f.key}`}>{f.label}</Label>
                  <Input
                    id={`contact-${f.key}`}
                    className="mt-1"
                    placeholder={f.placeholder}
                    value={form[f.key] ?? ""}
                    onChange={(e) => setForm({ ...form, [f.key]: e.target.value })}
                  />
                </div>
              ))}
              <div className="flex justify-end gap-2">
                <Button variant="outline" disabled={busy} onClick={() => setForm(null)}>
                  Ləğv et
                </Button>
                <Button disabled={busy} onClick={() => void save()}>
                  {busy ? "Gözləyin…" : "Yadda saxla"}
                </Button>
              </div>
            </div>
          ) : (
            <div className="space-y-2">
              {failed && <p className="py-4 text-center text-sm text-red-600">Əlaqə məlumatları yüklənmədi. Pəncərəni yenidən açın.</p>}
              {!contact && !failed && <p className="py-4 text-center text-sm text-muted-foreground">Əlaqə məlumatları hələ əlavə edilməyib.</p>}
              {contact && (
                <>
                  <div className="flex flex-col items-center gap-2 pb-2">
                    {contact.logoUrl && <img src={contact.logoUrl} alt={contact.name} className="h-20 max-w-48 object-contain" />}
                    <p className="text-lg font-semibold">{contact.name}</p>
                  </div>
                  {[contact.phone, contact.secondPhone].map(
                    (phone, i) =>
                      phone && (
                        <a key={i} href={dial(phone)} className={linkClass}>
                          <Phone className="size-4 shrink-0" />
                          <span className="flex-1">{phone}</span>
                          <span className="font-medium text-primary">Zəng et</span>
                        </a>
                      ),
                  )}
                  {contact.whatsApp && (
                    <a href={whatsAppLink(contact.whatsApp)} target="_blank" rel="noopener noreferrer" className={linkClass}>
                      <MessageCircle className="size-4 shrink-0" />
                      <span className="flex-1">{contact.whatsApp}</span>
                      <span className="font-medium text-primary">WhatsApp</span>
                    </a>
                  )}
                  {contact.email && (
                    <a href={`mailto:${contact.email}`} className={linkClass}>
                      <Mail className="size-4 shrink-0" />
                      <span className="break-all">{contact.email}</span>
                    </a>
                  )}
                  {contact.website && /^https?:\/\//i.test(contact.website) && (
                    <a href={contact.website} target="_blank" rel="noopener noreferrer" className={linkClass}>
                      <Globe className="size-4 shrink-0" />
                      <span className="break-all">{contact.website}</span>
                    </a>
                  )}
                  {contact.address && (
                    <div className={rowClass}>
                      <MapPin className="size-4 shrink-0" />
                      <span>{contact.address}</span>
                    </div>
                  )}
                  {contact.workHours && (
                    <div className={rowClass}>
                      <Clock className="size-4 shrink-0" />
                      <span>{contact.workHours}</span>
                    </div>
                  )}
                </>
              )}
              {/* Without the saved details an edit would overwrite them with an empty form. */}
              {isSuperAdmin && !failed && (
                <Button variant="outline" className="w-full" onClick={() => setForm({ ...EMPTY, ...contact })}>
                  {contact ? "Redaktə et" : "Əlaqə əlavə et"}
                </Button>
              )}
            </div>
          )}
        </DialogContent>
      </Dialog>
    </>
  );
}

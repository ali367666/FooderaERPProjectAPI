"use client";

import { useEffect, useState } from "react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { updateMyProfile, type MyProfile } from "@/lib/services/profile-service";

type Props = {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  profile: MyProfile;
  onSaved: () => void;
};

/** The signed-in user's own name and contacts. */
export function ProfileEditDialog({ open, onOpenChange, profile, onSaved }: Props) {
  const [fullName, setFullName] = useState("");
  const [email, setEmail] = useState("");
  const [phoneNumber, setPhoneNumber] = useState("");
  const [saving, setSaving] = useState(false);

  useEffect(() => {
    if (!open) return;
    setFullName(profile.fullName);
    setEmail(profile.email ?? "");
    setPhoneNumber(profile.phoneNumber ?? "");
    // Filled when the window opens; a profile reloaded behind it does not overwrite what is being typed.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [open]);

  const save = async () => {
    setSaving(true);
    try {
      await updateMyProfile({ fullName, email, phoneNumber });
      toast.success("Məlumatlar yadda saxlanıldı.");
      onOpenChange(false);
      onSaved();
    } catch (e) {
      toast.error(e instanceof Error ? e.message : "Yadda saxlanılmadı.");
    } finally {
      setSaving(false);
    }
  };

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="sm:max-w-md">
        <DialogHeader>
          <DialogTitle>Məlumatları dəyiş</DialogTitle>
          <DialogDescription>E-poçt ilə daxil olursunuzsa, yeni ünvanla daxil olacaqsınız.</DialogDescription>
        </DialogHeader>
        <form
          className="space-y-3"
          onSubmit={(e) => {
            e.preventDefault();
            void save();
          }}
        >
          <div>
            <Label htmlFor="profile-name">Ad, soyad</Label>
            <Input id="profile-name" className="mt-1" value={fullName} onChange={(e) => setFullName(e.target.value)} />
          </div>
          <div>
            <Label htmlFor="profile-email">E-poçt</Label>
            <Input id="profile-email" type="email" className="mt-1" value={email} onChange={(e) => setEmail(e.target.value)} />
          </div>
          <div>
            <Label htmlFor="profile-phone">Telefon</Label>
            <Input id="profile-phone" className="mt-1" placeholder="+994 50 000 00 00" value={phoneNumber} onChange={(e) => setPhoneNumber(e.target.value)} />
          </div>
          <DialogFooter>
            <Button type="button" variant="outline" disabled={saving} onClick={() => onOpenChange(false)}>
              Ləğv et
            </Button>
            <Button type="submit" disabled={saving || !fullName.trim()}>
              {saving ? "Gözləyin…" : "Yadda saxla"}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  );
}

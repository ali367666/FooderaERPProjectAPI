"use client";

import { useEffect, useState } from "react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { useLogout } from "@/hooks/use-logout";
import { changeMyPassword } from "@/lib/services/profile-service";

type Props = {
  open: boolean;
  onOpenChange: (open: boolean) => void;
};

/** Changes the signed-in user's password; every session, this one too, then signs in again. */
export function ChangePasswordDialog({ open, onOpenChange }: Props) {
  const logout = useLogout();
  const [currentPassword, setCurrentPassword] = useState("");
  const [newPassword, setNewPassword] = useState("");
  const [repeated, setRepeated] = useState("");
  const [saving, setSaving] = useState(false);

  useEffect(() => {
    if (open) return;
    setCurrentPassword("");
    setNewPassword("");
    setRepeated("");
  }, [open]);

  const save = async () => {
    if (newPassword !== repeated) {
      toast.error("Yeni parol iki dəfə eyni yazılmalıdır.");
      return;
    }
    setSaving(true);
    try {
      await changeMyPassword({ currentPassword, newPassword });
      toast.success("Parol dəyişdirildi. Yeni parolla daxil olun.");
      onOpenChange(false);
      logout();
    } catch (e) {
      toast.error(e instanceof Error ? e.message : "Parol dəyişdirilmədi.");
    } finally {
      setSaving(false);
    }
  };

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="sm:max-w-md">
        <DialogHeader>
          <DialogTitle>Parolu dəyiş</DialogTitle>
          <DialogDescription>Ən azı 6 simvol, içində kiçik hərf və rəqəm (superadmin üçün ən azı 12).</DialogDescription>
        </DialogHeader>
        <form
          className="space-y-3"
          onSubmit={(e) => {
            e.preventDefault();
            void save();
          }}
        >
          <div>
            <Label htmlFor="password-current">Hazırkı parol</Label>
            <Input id="password-current" type="password" autoComplete="current-password" className="mt-1" value={currentPassword} onChange={(e) => setCurrentPassword(e.target.value)} />
          </div>
          <div>
            <Label htmlFor="password-new">Yeni parol</Label>
            <Input id="password-new" type="password" autoComplete="new-password" className="mt-1" value={newPassword} onChange={(e) => setNewPassword(e.target.value)} />
          </div>
          <div>
            <Label htmlFor="password-repeat">Yeni parol (təkrar)</Label>
            <Input id="password-repeat" type="password" autoComplete="new-password" className="mt-1" value={repeated} onChange={(e) => setRepeated(e.target.value)} />
          </div>
          <DialogFooter>
            <Button type="button" variant="outline" disabled={saving} onClick={() => onOpenChange(false)}>
              Ləğv et
            </Button>
            <Button type="submit" disabled={saving || !currentPassword || !newPassword || !repeated}>
              {saving ? "Gözləyin…" : "Parolu dəyiş"}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  );
}

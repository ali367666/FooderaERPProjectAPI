"use client";

import { Printer as PrinterIcon } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import type { Printer } from "@/lib/services/printer-service";

export function PrinterChoiceDialog({
  printers,
  onAnswer,
}: {
  printers: Printer[] | null;
  onAnswer: (printer: Printer | null) => void;
}) {
  return (
    <Dialog open={printers !== null} onOpenChange={(open) => !open && onAnswer(null)}>
      <DialogContent className="sm:max-w-sm">
        <DialogHeader>
          <DialogTitle>Çek hansı printerdən çıxsın?</DialogTitle>
          <DialogDescription>Bu monitorun əsas printerlərindən birini seçin.</DialogDescription>
        </DialogHeader>
        {printers?.map((printer) => (
          <Button key={printer.id} size="lg" className="w-full" onClick={() => onAnswer(printer)}>
            <PrinterIcon className="mr-2 h-5 w-5" />
            {printer.name}
          </Button>
        ))}
      </DialogContent>
    </Dialog>
  );
}

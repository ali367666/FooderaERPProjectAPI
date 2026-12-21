"use client";

import { useCallback, useState } from "react";
import { PrinterChoiceDialog } from "@/components/printers/printer-choice-dialog";
import type { Printer } from "@/lib/services/printer-service";

type Pending = { printers: Printer[]; resolve: (printer: Printer | null) => void };

/** With one printer it is used at once; with more the cashier is asked. Null means the cashier closed the question. */
export function usePrinterChoice() {
  const [pending, setPending] = useState<Pending | null>(null);

  const choosePrinter = useCallback(
    (printers: Printer[]) =>
      printers.length <= 1
        ? Promise.resolve(printers[0] ?? null)
        : new Promise<Printer | null>((resolve) => setPending({ printers, resolve })),
    [],
  );

  const answer = (printer: Printer | null) => {
    pending?.resolve(printer);
    setPending(null);
  };

  return {
    choosePrinter,
    printerChoiceDialog: <PrinterChoiceDialog printers={pending?.printers ?? null} onAnswer={answer} />,
  };
}

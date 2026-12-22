'use client'

import * as DialogPrimitive from '@radix-ui/react-dialog'
import { TriangleAlertIcon } from 'lucide-react'

import { Button } from '@/components/ui/button'

type Props = {
  onStay: () => void
  onLeave: () => void
  /** Absent for a window that has no draft of its own. */
  onKeep?: () => void
}

/** Shown inside an add / edit window that someone tried to close with text typed and not saved. */
export function DialogUnsavedWarning({ onStay, onLeave, onKeep }: Props) {
  return (
    <div
      role="alertdialog"
      aria-label="Məlumatlar saxlanılmayıb"
      className="sticky top-0 z-20 grid gap-3 rounded-md border border-amber-400 bg-amber-50 p-3 text-sm text-amber-950 shadow-md"
    >
      <p className="flex items-start gap-2">
        <TriangleAlertIcon className="mt-0.5 size-4 shrink-0" />
        <span>
          Məlumatlar yadda saxlanılmayıb. Saxlamadan çıxsanız, doldurduğunuz məlumat itəcək.
        </span>
      </p>
      <div className="flex flex-wrap justify-end gap-2">
        <Button type="button" size="sm" onClick={onStay} autoFocus>
          Davam et
        </Button>
        {onKeep && (
          <DialogPrimitive.Close asChild>
            <Button type="button" size="sm" variant="secondary" onClick={onKeep}>
              Qaralama kimi saxla
            </Button>
          </DialogPrimitive.Close>
        )}
        <DialogPrimitive.Close asChild>
          <Button type="button" size="sm" variant="outline" onClick={onLeave}>
            Saxlamadan çıx
          </Button>
        </DialogPrimitive.Close>
      </div>
    </div>
  )
}

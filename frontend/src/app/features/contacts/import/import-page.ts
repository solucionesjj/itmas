import {
  Component,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { MatTableModule } from '@angular/material/table';
import { RouterLink } from '@angular/router';
import { ApiError } from '../../../core/models/api-error';
import { problemMessage } from '../../../core/models/problem-message';
import { FileDownload } from '../../../core/services/file-download';
import { NotificationService } from '../../../core/services/notification-service';
import { statusClasses } from '../../../shared/models/status-tone';
import { ContactsApi } from '../data/contacts-api';
import { ImportResult, ImportRow, LIMITS } from '../data/contacts.models';
import {
  IMPORT_FIELDS,
  ROW_FILTERS,
  RowFilter,
  STATUS_LABELS,
  STATUS_TONES,
  counted,
  importedText,
  reasonOf,
} from './import-labels';

const TOO_BIG = 'El archivo supera 1 MB. Divídelo en varios.';
const UNREADABLE =
  'No se pudo leer el archivo. Guárdalo como libro de Excel (.xlsx) sin contraseña.';

/**
 * Import of contacts from Excel (SPEC-0013 §8.2): choose the file, see what would happen without saving anything, and confirm.
 * The file is read once: what is confirmed are the same bytes that were previewed, even if the file changes meanwhile.
 */
@Component({
  selector: 'app-import-page',
  imports: [
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatPaginatorModule,
    MatProgressBarModule,
    MatSelectModule,
    MatTableModule,
    RouterLink,
  ],
  templateUrl: './import-page.html',
  styleUrls: ['../contacts-page.scss', './import-page.scss'],
})
export class ImportPage {
  private readonly api = inject(ContactsApi);
  private readonly download = inject(FileDownload);
  private readonly notifications = inject(NotificationService);

  protected readonly fields = IMPORT_FIELDS;
  protected readonly columns = [
    'row',
    'status',
    ...IMPORT_FIELDS.map(({ field }) => field),
    'reason',
  ];
  protected readonly filters = ROW_FILTERS;
  protected readonly statusLabels: Readonly<Record<string, string>> = STATUS_LABELS;
  protected readonly reasonOf = reasonOf;
  protected readonly counted = counted;
  protected readonly statusClass = (row: ImportRow): string =>
    `${statusClasses(STATUS_TONES[row.status])} itmas-status-dot`;

  private readonly injector = inject(Injector);
  private readonly chooseButton = viewChild.required('choose', { read: ElementRef });
  private readonly title = viewChild('title', { read: ElementRef });

  private content: ArrayBuffer | null = null;
  protected readonly fileName = signal('');
  protected readonly busy = signal<'preview' | 'import' | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly result = signal<ImportResult | null>(null);

  protected readonly filter = signal<RowFilter>('all');
  protected readonly pageIndex = signal(0);
  protected readonly pageSize = signal(50);

  /** What a screen reader announces when the file is reviewed or imported. */
  protected readonly status = computed(() => {
    const result = this.result();
    if (!result) {
      return '';
    }
    const { new: created, existing, repeated, invalid } = result.counts;
    return result.dryRun
      ? `Vista previa lista: ${[
          counted(created, 'nuevo', 'nuevos'),
          counted(existing, 'ya existe', 'ya existen'),
          counted(repeated, 'repetido', 'repetidos'),
          `${invalid} con errores`,
        ].join(', ')}.`
      : importedText(created);
  });
  protected readonly importedText = importedText;

  protected readonly differentCount = computed(() => this.count('existing', 'different'));
  protected readonly withoutDataCount = computed(() => this.count('withoutData'));
  protected readonly filterCounts = computed(() => {
    const rows = this.result()?.rows ?? [];
    return new Map(
      ROW_FILTERS.map(({ id, matches }) => [id, rows.filter((row) => matches(row)).length]),
    );
  });
  protected readonly filteredRows = computed(() => {
    const matches = ROW_FILTERS.find(({ id }) => id === this.filter())!.matches;
    return (this.result()?.rows ?? []).filter((row) => matches(row));
  });
  protected readonly shownRows = computed(() => {
    const start = this.pageIndex() * this.pageSize();
    return this.filteredRows().slice(start, start + this.pageSize());
  });

  protected downloadTemplate(): void {
    this.api.downloadTemplate().subscribe({
      next: (file) => this.download.save(file, 'plantilla-contactos.xlsx'),
      error: (error: unknown) =>
        this.notifications.error(problemMessage(error, 'No se pudo descargar la plantilla.')),
    });
  }

  protected async choose(input: HTMLInputElement): Promise<void> {
    const file = input.files?.[0];
    if (!file || this.busy()) {
      return;
    }

    this.restart();
    this.fileName.set(file.name);
    if (!file.name.toLowerCase().endsWith('.xlsx')) {
      this.error.set(UNREADABLE);
    } else if (file.size > LIMITS.importBytes) {
      this.error.set(TOO_BIG);
    } else {
      this.busy.set('preview');
      try {
        this.content = await file.arrayBuffer();
      } catch {
        // The file was moved, or another program has it.
        this.busy.set(null);
        this.error.set(UNREADABLE);
      }
    }

    // Emptied, so that choosing the same file again, once corrected, reads it again.
    input.value = '';
    if (this.content) {
      this.send(this.content, true);
    }
  }

  protected confirm(): void {
    if (this.content && !this.busy() && this.result()?.counts.new) {
      this.busy.set('import');
      this.send(this.content, false);
    }
  }

  protected cancel(): void {
    this.restart();
    this.focus(() => this.chooseButton());
  }

  private restart(): void {
    this.content = null;
    this.fileName.set('');
    this.error.set(null);
    this.result.set(null);
  }

  protected show(filter: RowFilter): void {
    this.filter.set(filter);
    this.pageIndex.set(0);
  }

  protected onPage(event: PageEvent): void {
    this.pageSize.set(event.pageSize);
    this.pageIndex.set(event.pageIndex);
  }

  private send(content: ArrayBuffer, dryRun: boolean): void {
    this.error.set(null);
    this.api.importContacts(content, dryRun).subscribe({
      next: (result) => {
        this.busy.set(null);
        this.result.set(result);
        this.show(result.counts.invalid > 0 ? 'invalid' : result.counts.new > 0 ? 'new' : 'all');
        if (!result.dryRun) {
          this.content = null;
        }
        this.focus(() => this.title());
      },
      error: (error: unknown) => {
        this.busy.set(null);
        this.error.set(
          error instanceof ApiError && error.status === 413
            ? TOO_BIG
            : problemMessage(
                error,
                dryRun
                  ? 'No se pudo revisar el archivo.'
                  : 'No se pudieron importar los contactos.',
              ),
        );
      },
    });
  }

  /** The button that was used is no longer there: without this, the keyboard would begin again from the top of the page. */
  private focus(target: () => ElementRef<HTMLElement> | undefined): void {
    afterNextRender(() => target()?.nativeElement.focus(), { injector: this.injector });
  }

  /** How many rows meet every filter. */
  private count(...filters: RowFilter[]): number {
    const rules = ROW_FILTERS.filter(({ id }) => filters.includes(id));
    return (this.result()?.rows ?? []).filter((row) => rules.every(({ matches }) => matches(row)))
      .length;
  }
}

/* File > Automatic Backups...: the schedule, server folder, and number kept for automatic backup ZIPs, the same in every app. */
import { syncDropdowns } from './dropdowns.js';
import { $, api, closeMenus, formatTime, notify } from './shared.js';

export class AutoBackup {
  constructor(app) {
    this.busy = false;
    const dialog = $('#autoBackupDialog');
    $('#autoBackupNav').addEventListener('click', async () => {
      closeMenus();
      if (!app.authenticated) return;
      try {
        this.show(await api('auto-backup'));
      } catch (error) {
        notify(`Could not open Automatic Backups: ${error.message}`, true);
        return;
      }
      dialog.showModal();
    });
    $('#autoBackupFrequency').addEventListener('change', () => this.showFrequency());
    dialog.addEventListener('cancel', event => { if (this.busy) event.preventDefault(); });
    $('#autoBackupForm').addEventListener('submit', async event => {
      event.preventDefault();
      await this.work(async () => {
        const state = await this.save();
        dialog.close();
        notify(state.enabled ? `Automatic backups saved. Next backup: ${formatTime(state.nextRunAt)}.` : 'Automatic backups are off.');
      });
    });
    // Saves what the dialog shows first, so Back Up Now tests the folder you just typed.
    $('#autoBackupRun').addEventListener('click', async () => {
      if (!$('#autoBackupForm').reportValidity()) return;
      $('#autoBackupStatus').textContent = 'Saving a backup...';
      await this.work(async () => {
        await this.save();
        this.show(await api('auto-backup/run', 'POST', undefined, 600000));
      });
    });
  }

  showFrequency() {
    const frequency = $('#autoBackupFrequency').value;
    $('#autoBackupDayField').hidden = frequency !== 'weekly';
    $('#autoBackupTimeLabel').textContent = frequency === 'hourly' ? 'Time (only the minutes are used)' : 'Time';
  }

  show(state) {
    $('#autoBackupEnabled').checked = state.enabled;
    $('#autoBackupFrequency').value = state.frequency;
    $('#autoBackupDay').value = String(state.day);
    $('#autoBackupTime').value = state.time;
    $('#autoBackupFolder').value = state.folder;
    $('#autoBackupKeep').value = String(state.keep);
    $('#autoBackupTimeZone').textContent = state.timeZone ? ` (${state.timeZone})` : '';
    $('#autoBackupStatus').textContent = [
      state.lastSuccessAt ? `Last backup: ${state.lastFile}, ${formatTime(state.lastSuccessAt)}.` : 'No automatic backup has been saved yet.',
      state.nextRunAt ? `Next backup: ${formatTime(state.nextRunAt)}.` : 'Automatic backups are off.'
    ].join('\n');
    $('#autoBackupError').textContent = state.lastError ?? '';
    this.showFrequency();
    syncDropdowns($('#autoBackupDialog'));
  }

  save() {
    return api('auto-backup', 'PUT', {
      enabled: $('#autoBackupEnabled').checked, frequency: $('#autoBackupFrequency').value, day: Number($('#autoBackupDay').value),
      time: $('#autoBackupTime').value, folder: $('#autoBackupFolder').value, keep: Number($('#autoBackupKeep').value)
    });
  }

  /** Runs one request with the buttons disabled; a refusal is shown in the dialog. */
  async work(task) {
    if (this.busy) return;
    this.busy = true;
    $('#autoBackupError').textContent = '';
    $('#autoBackupDialog').querySelectorAll('.dialog-actions button').forEach(button => { button.disabled = true; });
    try {
      await task();
    } catch (error) {
      $('#autoBackupStatus').textContent = '';
      $('#autoBackupError').textContent = error.message;
    } finally {
      this.busy = false;
      $('#autoBackupDialog').querySelectorAll('.dialog-actions button').forEach(button => { button.disabled = false; });
    }
  }
}

// Note plug-ins: saves a note as a commlog or procedure note with the program's own rules (unsigned).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Linq;
using OpenPmsDentalBusiness;

namespace NotePlugins
{
    /// <summary>
    /// Saves a note through OpenPmsDentalBusiness, with the rules of the program's own forms:
    ///  - Commlog: WpfOD FrmCommItem (CommlogCreate permission, Commlogs.Insert, SecurityLogs entry).
    ///  - Procedure note: WpfOD FrmProcNoteAppend + FormProcEdit permission checks; the note history row
    ///    (procnote) is written by Procedures.Update when Note/UserNum/Signature change.
    /// Notes are saved unsigned. Signing stays in the program's own forms, whose signature key covers
    /// the note text (Procedures.GetSignatureKeyData, FrmCommItem.GetSignatureKey).
    /// </summary>
    internal static class NoteWriter
    {
        public static bool TrySaveCommlog(long patNum, long commTypeDefNum, string text, out string error)
        {
            error = null;
            // Shows the program's own "not authorized" message when it fails.
            if (!Security.IsAuthorized(EnumPermType.CommlogCreate))
            {
                error = "";
                return false;
            }
            Commlog commlog = new Commlog();
            commlog.PatNum = patNum;
            commlog.CommDateTime = DateTime.Now;
            commlog.CommType = commTypeDefNum > 0 ? commTypeDefNum : Commlogs.GetTypeAuto(CommItemTypeAuto.MISC);
            commlog.Note = text;
            commlog.Mode_ = CommItemMode.None;
            commlog.SentOrReceived = CommSentOrReceived.Neither;
            commlog.UserNum = Security.CurUser.UserNum;
            // User, not ProgramLink: Commlogs.IsAutomated treats any non-User source as automated,
            // and this note was authored by the signed-in user.
            commlog.CommSource = CommItemSource.User;
            commlog.Signature = "";
            commlog.SigIsTopaz = false;
            Commlogs.Insert(commlog);
            SecurityLogs.MakeLogEntry(EnumPermType.CommlogCreate, patNum, "Created by " + PluginInfo.Name + " plug-in (" + PluginInfo.NoteKind + ").");
            return true;
        }

        public static bool TryAppendProcNote(long procNum, string text, out string error)
        {
            error = null;
            Procedure procedure = Procedures.GetOneProc(procNum, includeNote: true);
            if (procedure == null || procedure.ProcNum == 0)
            {
                error = "The procedure no longer exists.";
                return false;
            }
            if (procedure.ProcStatus == ProcStat.D)
            {
                error = "The procedure was deleted.";
                return false;
            }
            long userNum = Security.CurUser.UserNum;
            // Same rule as FormProcEdit.FillControlsOnStartup: full note permission, or user note
            // permission when the note is the user's own or unsigned.
            bool canEditNote = Security.IsAuthorized(EnumPermType.ProcedureNoteFull, suppressMessage: true)
                || (Security.IsAuthorized(EnumPermType.ProcedureNoteUser, suppressMessage: true)
                    && (procedure.UserNum == userNum || string.IsNullOrEmpty(procedure.Signature)));
            if (!canEditNote)
            {
                error = "You need the 'Procedure Notes (full)' permission, or 'Procedure Notes (user)' for your own or unsigned notes.";
                return false;
            }
            if (procedure.ProcStatus == ProcStat.C || procedure.ProcStatus == ProcStat.EC || procedure.ProcStatus == ProcStat.EO)
            {
                // FormProcEdit gates textNotes on ProcCompleteNote (ProcExistingEdit for EC/EO), with date locks.
                EnumPermType perm = GroupPermissions.SwitchExistingPermissionIfNeeded(EnumPermType.ProcCompleteNote, procedure);
                if (!Security.IsAuthorized(perm, Procedures.GetDateForPermCheck(procedure), suppressMessage: false))
                {
                    error = "";
                    return false;
                }
            }
            Procedure procedureOld = procedure.Copy();
            // Append with a date/time/user stamp, exactly like FrmProcNoteAppend.butSave_Click.
            // This also works for locked procedures, where the program only allows appending.
            string stamp = DateTime.Now.ToShortDateString() + " " + DateTime.Now.ToShortTimeString() + " "
                + Security.CurUser.UserName + ":  " + text;
            procedure.Note = string.IsNullOrEmpty(procedure.Note) ? stamp : procedure.Note + "\r\n" + stamp;
            procedure.UserNum = userNum;
            // The old signature covered the old text and user; it is no longer valid.
            procedure.Signature = "";
            procedure.SigIsTopaz = false;
            NotifySignatureCleared(procedureOld, procedure);
            Procedures.Update(procedure, procedureOld);
            SecurityLogs.MakeLogEntry(EnumPermType.ProcEdit, procedure.PatNum,
                ProcedureCodes.GetStringProcCode(procedure.CodeNum, doThrowIfMissing: false)
                + " (" + procedure.ProcStatus + "), " + procedure.ProcDate.ToShortDateString()
                + ", procedure note appended by " + PluginInfo.Name + " plug-in.");
            return true;
        }

        /// <summary>FrmProcNoteAppend raises a SignatureCleared alert for the previous signer.</summary>
        private static void NotifySignatureCleared(Procedure procedureOld, Procedure procedure)
        {
            if (procedureOld.UserNum == procedure.UserNum || string.IsNullOrEmpty(procedureOld.Signature))
            {
                return;
            }
            if (!AlertSubs.GetAllAlertTypesForUser(procedureOld.UserNum).Contains(AlertType.SignatureCleared))
            {
                return;
            }
            string procCode = ProcedureCodes.GetStringProcCode(procedureOld.CodeNum, doThrowIfMissing: false);
            string kind = procCode == "~GRP~" ? "Group" : "Procedure";
            AlertItems.Insert(new AlertItem
            {
                Actions = ActionType.MarkAsRead | ActionType.Delete,
                Description = kind + " Note Changed for PatNum: " + procedureOld.PatNum + " Date: "
                    + procedureOld.ProcDate.ToShortDateString() + " Procedure Code: " + procCode,
                Severity = SeverityType.Low,
                Type = AlertType.SignatureCleared,
                UserNum = procedureOld.UserNum,
                ClinicNum = procedureOld.ClinicNum
            });
        }
    }
}

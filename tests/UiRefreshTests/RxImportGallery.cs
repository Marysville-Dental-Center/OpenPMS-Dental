// The gallery of RX-IMPORT (docs/specs/rx-setup-import.md, section 7; docs/port-notes/RX-IMPORT.md): the import preview (FormRxImportPreview)
// with the rows of a synthetic file, one of them already in the list. FitGallery runs no Load and has no database, so the window's rows are
// given here and its Load run, only when OPMS_UI_RXIMPORT_GALLERY=1: its other pictures stay as they are. Nothing is shown; no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;

namespace UiRefreshTests {
	public static class RxImportGallery {
		public const string VARIABLE="OPMS_UI_RXIMPORT_GALLERY";
		public const string WINDOW="OpenPmsDental.FormRxImportPreview";

		///<summary>The example file of the how-to (docs/how-to/import-prescription-templates.md), plus one row already in the list.</summary>
		public const string SAMPLE_FILE="Drug,Sig,Disp,Refills,Notes,IsControlled,IsProcRequired,PatientInstruction,RxCui\r\n"
			+"Amoxicillin 500 mg,Take 1 capsule three times a day until gone,21,0,For dental infection,0,0,Take with food. Finish every capsule.,308191\r\n"
			+"Ibuprofen 600 mg,Take 1 tablet every 6 hours as needed for pain,20,0,,0,0,Take with food or milk.,197806\r\n"
			+"Chlorhexidine 0.12% rinse,Rinse with 15 ml for 30 seconds twice a day,1 bottle (473 ml),1,,0,0,Do not swallow. Do not eat or drink for 30 minutes after.,\r\n"
			+"Acetaminophen 325 mg,Take 2 tablets every 6 hours as needed,24,0,,0,0,,\r\n";

		public static void Prepare(Control root,string window) {
			if(window!=WINDOW || Environment.GetEnvironmentVariable(VARIABLE)!="1") {
				return;
			}
			RxDefImportResult result=RxDefImport.Parse(Encoding.UTF8.GetBytes(SAMPLE_FILE));
			if(result.IsRefused) {
				throw new InvalidOperationException("The sample file is refused: "+string.Join(" ",result.ListProblems));
			}
			RxDefImport.MarkAlreadyThere(result.ListRows,new List<RxDef> {
				new RxDef { Drug="Acetaminophen 325 mg",Sig="Take 2 tablets every 6 hours as needed",Disp="24",Refills="0",Notes="",PatientInstruction="" },
			});
			Form form=root as Form ?? root.FindForm();//FitGallery gives the window's client panel
			Type type=form.GetType();
			type.GetField("_listRows",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(form,result.ListRows);
			type.GetField("_path",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(form,"templates.csv");
			type.GetMethod("FormRxImportPreview_Load",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(form,new object[] { null,EventArgs.Empty });
		}
	}
}

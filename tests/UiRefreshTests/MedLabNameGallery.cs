// Gallery G-LAB-NAME (docs/port-notes/BUGS-MEDLAB.md, bug 45): Medical Lab Edit with a lab whose message has another name than the chart (state labname), and one without a patient (labname-none), drawn by
// FitGallery at 100% and 150%: OPMS_UI_FIT_GALLERY_WINDOWS=OpenPmsDental.FormMedLabEdit#labname,OpenPmsDental.FormMedLabEdit#labname-none. The program's own text is used; the third state draws the
// pictures before (state labname-before: the window without it, in a build of the window as it was). Nothing is shown; no database. Fictional values only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Reflection;
using System.Windows.Forms;
using OpenPmsDentalBusiness.HL7;

namespace UiRefreshTests {
	public static class MedLabNameGallery {
		public const string WINDOW="OpenPmsDental.FormMedLabEdit";
		public const string STATE="labname";
		public const string STATE_NONE="labname-none";
		public const string STATE_BEFORE="labname-before";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		public static bool IsState(string window,string state) {
			return window==WINDOW && (state==STATE || state==STATE_NONE || state==STATE_BEFORE);
		}

		public static void Prepare(Control root,string window,string state) {
			if(!IsState(window,state)) {
				return;
			}
			Form form=root as Form ?? root.FindForm() ?? throw new InvalidOperationException(window+" has no form.");
			void Set(string field,string text) {
				((Control)form.GetType().GetField(field,FLAGS)!.GetValue(form)!).Text=text;
			}
			bool isNone=state==STATE_NONE;
			Set("textSpecimenNumber","08512345670");
			Set("textPatID",isNone ? "" : "1042");
			Set("textPatLName",isNone ? "" : "Example");
			Set("textPatFName",isNone ? "" : "Jane");
			Set("textPatMiddleI",isNone ? "" : "M");
			Set("textBirthdate",isNone ? "" : "2/10/1980");
			Set("textGender",isNone ? "" : "Female");
			Set("textFasting","Yes");
			Set("textPatSSN",isNone ? "" : "****-**-0000");
			Set("textPhysicianName","Sample, Sam");
			Set("textPhysicianNPI","1234567893");
			Set("textDateTCollect","03/01/2026 08:00 AM");
			Set("textDateTReport","03/01/2026 02:00 PM");
			Set("textDateEntered","3/1/2026");
			Set("textTestsOrd","001 - Glucose\r\n002 - Lipid Panel");
			if(state==STATE_BEFORE) {
				return;
			}
			//The longest name the laboratory sends, so that the text is as long as it gets.
			MedLabMessagePatient medLabMessagePatient=new MedLabMessagePatient { LName="FICTIONAL-LONGNAMESAMPLES",FName="MAXIMILIANA-JOS",Birthdate=new DateTime(1981,12,31) };
			MethodInfo methodInfoText=form.GetType().GetMethod("GetTextAnother",FLAGS)!;
			MethodInfo methodInfoSet=form.GetType().GetMethod("SetMessagePatient",FLAGS)!;
			string text=isNone ? "The laboratory's message is for "+medLabMessagePatient+"." : (string)methodInfoText.Invoke(form,new object[] { medLabMessagePatient,"name and birth date" })!;
			methodInfoSet.Invoke(form,new object[] { text,!isNone });
		}
	}
}

// An eForm with a label or the layout of a medication list that can't be read: the form is shown, filled, saved, printed and closed all the same, on the real fill control, and the stored text stays as it is.
// Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.Drawing;
using OpenPmsDentalBusiness;

namespace EFormPrintTests {
	[TestClass]
	public class EFormUnreadableLabelTests {
		private const string RICH="<FlowDocument><Paragraph><Run FontWeight=\"Bold\">Rich words</Run></Paragraph></FlowDocument>";
		///<summary>Each with what is shown of it.</summary>
		private static readonly (string stored,string shown)[] _arrayUnreadable=new[] {
			("Plain words, 1 & 2\r\nSecond line","Plain words, 1 & 2|Second line"),
			("<FlowDocument><Paragraph><Run FontWeight=\"Bold\">Sample St & 1st Ave</Run></Paragraph></FlowDocument>","Sample St & 1st Ave"),//as earlier versions filled in an address
			("<FlowDocument><Paragraph><Run>Not closed &amp; so</Paragraph>","Not closed & so"),
			("<Section xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\"><Paragraph>Another root</Paragraph></Section>","Another root"),
			("<5 years old?","<5 years old?"),
			("Typed\vin Word","Typedin Word"),//a character that XML can't hold
			("<FlowDocument><Paragraph>Pasted\v \U0001F9B7 & so</Paragraph></FlowDocument>","Pasted \U0001F9B7 & so"),
		};

		[TestInitialize]
		public void TestInitialize() {
			EFormPrintDb.Begin();
		}

		#region The control
		private static EFormField Field(EnumEFormFieldType eFormFieldType,string label="",string value="") {
			return new EFormField { FieldType=eFormFieldType,DbLink="",ValueString=value,ValueLabel=label,PickListVis="",PickListDb="",ConditionalParent="",ConditionalValue="",ReportableName="",FontScale=100 };
		}

		private static CtrlEFormFill MakeFill(List<EFormField> listEFormFields,bool isSetupMode=false) {
			CtrlEFormFill ctrlEFormFill=new CtrlEFormFill { ListEFormFields=listEFormFields,PatNum=EFormPrintDb.PatNum,Zoom=1,Width=500,Height=650,IsSetupMode=isSetupMode };
			ctrlEFormFill.Measure(new Size(500,650));
			ctrlEFormFill.Arrange(new Rect(new Size(500,650)));
			ctrlEFormFill.UpdateLayout();
			ctrlEFormFill.RefreshLayout();
			ctrlEFormFill.UpdateLayout();
			return ctrlEFormFill;
		}

		private static RichTextBox Box(EFormField eFormField) {
			return (RichTextBox)((WpfControls.UI.TextRich)((Border)eFormField.TagOD).Child).FindName("richTextBox");
		}

		private static string GetShown(FlowDocument flowDocument) {
			return new TextRange(flowDocument.ContentStart,flowDocument.ContentEnd).Text.TrimEnd('\r','\n').Replace("\r\n","|");
		}
		#endregion The control

		///<summary>It threw while the form was laid out, so nothing after it was there, and neither Save nor Close worked.</summary>
		[TestMethod]
		public void ALabelThatIsNoRichText_IsShown_AndStaysAsItIsStored() {
			StaRunner.Run(() => {
				List<EFormField> listEFormFields=new List<EFormField> { Field(EnumEFormFieldType.Label,RICH) };
				listEFormFields.AddRange(_arrayUnreadable.Select(x => Field(EnumEFormFieldType.Label,x.stored)));
				listEFormFields.Add(Field(EnumEFormFieldType.Label,"   "));
				listEFormFields.Add(Field(EnumEFormFieldType.TextField,"Notes"));
				listEFormFields.Add(Field(EnumEFormFieldType.SigBox,"Signature"));
				CtrlEFormFill ctrlEFormFill=MakeFill(listEFormFields);
				CollectionAssert.AreEqual(_arrayUnreadable.Select(x => x.shown).Prepend("Rich words").Append("").ToArray(),
					listEFormFields.FindAll(x => x.FieldType==EnumEFormFieldType.Label).Select(x => GetShown(Box(x).Document)).ToArray());
				Assert.AreEqual(FontWeights.Bold,Box(listEFormFields[2]).Document.Blocks.OfType<Paragraph>().Single().Inlines.OfType<Run>().Single().FontWeight,"What is rich in it stays so.");
				//The size of the window changes, and it is saved: twice what the window does
				for(int i=0;i<2;i++) {
					ctrlEFormFill.DoFinishAnswers=i==1;
					ctrlEFormFill.CheckTopazSignaturesReachable();
					ctrlEFormFill.FillFieldsFromControls();
					ctrlEFormFill.RefreshLayout();
				}
				CollectionAssert.AreEqual(_arrayUnreadable.Select(x => x.stored).ToArray(),listEFormFields.GetRange(1,_arrayUnreadable.Length).Select(x => x.ValueLabel).ToArray());
				EForm eForm=new EForm { FormType=EnumEFormType.PatientForm,ListEFormFields=listEFormFields };
				Assert.AreEqual("",EForms.Validate(eForm,null,doKeepAnswers:false).ErrorMsg);
				//What somebody types in it is kept, as rich text from then on
				Box(listEFormFields[1]).AppendText(" typed");
				ctrlEFormFill.FillFieldsFromControls();
				StringAssert.StartsWith(listEFormFields[1].ValueLabel,"<FlowDocument>");
				string reasonUnreadable;
				StringAssert.Contains(GetShown(EFormFields.DeserializeFlowDocument(listEFormFields[1].ValueLabel,out reasonUnreadable)),"Second line typed");
				Assert.AreEqual("",reasonUnreadable);
				//Print, and Save to Images, which goes the same way
				Printout printout=new Printout { FuncPrintPage=ctrlEFormFill.Pd_PrintPage,thicknessMarginInches=new Thickness(0.5) };
				ctrlEFormFill.PagesPrinted=0;
				WpfControls.PrinterL.CreateFixedDocument(printout);
				Assert.IsTrue(printout.FixedDocument_.Pages.Count>=1);
				return true;
			});
		}

		[TestMethod]
		public void InTheLayoutsWindow_TheyAreShownToo_AlsoWithACondition() {
			StaRunner.Run(() => {
				List<EFormField> listEFormFields=new List<EFormField> { Field(EnumEFormFieldType.CheckBox,"Any pets?") };
				listEFormFields.AddRange(_arrayUnreadable.Select(x => Field(EnumEFormFieldType.Label,x.stored)));
				listEFormFields.ForEach(x => x.ConditionalParent=x.FieldType==EnumEFormFieldType.Label ? "Any pets?" : "");
				MakeFill(listEFormFields,isSetupMode:true);
				CollectionAssert.AreEqual(_arrayUnreadable.Select(x => x.shown+" (cnd)").ToArray(),listEFormFields.Skip(1).Select(x => GetShown(Box(x).Document)).ToArray());
				CollectionAssert.AreEqual(_arrayUnreadable.Select(x => x.stored).ToArray(),listEFormFields.Skip(1).Select(x => x.ValueLabel).ToArray());
				return true;
			});
		}

		///<summary>Where such labels come from: the patient's words went into the label's XML as they are.</summary>
		[TestMethod]
		public void ThePatientsWords_WithSignsOfXml_LeaveTheLabelReadable() {
			Patient patient=new Patient { LName="Markup",FName="Synthetic",Address="1 Sample St\v & 1st <rear>",PatStatus=PatientStatus.Patient,Birthdate=new DateTime(1990,1,1) };
			long patNum=Patients.Insert(patient,false);
			StaRunner.Run(() => {
				EForm eForm=new EForm { PatNum=patNum,FormType=EnumEFormType.PatientForm,ListEFormFields=new List<EFormField> {
					Field(EnumEFormFieldType.Label,"<FlowDocument><Paragraph>Lives at [address].</Paragraph></FlowDocument>"),Field(EnumEFormFieldType.Label,"Lives at [address].") } };
				EFormFiller.FillFields(eForm);
				string reasonUnreadable;
				Assert.AreEqual("Lives at 1 Sample St & 1st <rear>.",GetShown(EFormFields.DeserializeFlowDocument(eForm.ListEFormFields[0].ValueLabel,out reasonUnreadable)));
				Assert.AreEqual("",reasonUnreadable);
				Assert.AreEqual("Lives at 1 Sample St\v & 1st <rear>.",eForm.ListEFormFields[1].ValueLabel,"Plain text has no signs of XML in it.");
				return true;
			});
		}

		///<summary>What the OpenPMS API does with them too.</summary>
		[TestMethod]
		public void AValueInARichLabel_HasOnlyWhatXmlHolds() {
			Assert.AreEqual("a &amp; b &lt;c&gt; \"d\" 'e' \U0001F9B7\t\r\nf",EFormFields.ToXmlText("a & b <c> \"d\" 'e' \U0001F9B7\t\r\nf"));
			Assert.AreEqual("abcdefg",EFormFields.ToXmlText("a\vb\0c\u001Fd\uFFFEe\uD83Ef\uDDB7g"),"Half of a pair alone is no character.");
			Assert.AreEqual("",EFormFields.ToXmlText(null));
			Assert.IsTrue(EFormFields.IsRichText(" \r\n\t<FlowDocument xml:space=\"preserve\">"));
			foreach(string label in new[] { null,"","Words <FlowDocument>","<flowdocument>","<Section>","<\u00ADFlowDocument>" }) {//the last is the same for a comparison by language
				Assert.IsFalse(EFormFields.IsRichText(label),label);
			}
		}

		[TestMethod]
		[DataRow("","Medication List")]
		[DataRow("null","Medication List")]
		[DataRow("{\"Title\":","Medication List")]
		[DataRow("What do you take?","What do you take?")]
		public void AMedicationListWhoseLayoutCannotBeRead_HasTheOrdinaryOne(string layout,string title) {
			StaRunner.Run(() => {
				foreach(bool isSetupMode in new[] { false,true }) {
					List<EFormField> listEFormFields=new List<EFormField> { Field(EnumEFormFieldType.MedicationList,layout),Field(EnumEFormFieldType.SigBox,"Signature") };
					CtrlEFormFill ctrlEFormFill=MakeFill(listEFormFields,isSetupMode);
					StackPanel stackPanelVert=(StackPanel)((Border)listEFormFields[0].TagOD).Child;
					Assert.AreEqual(title,((StackPanel)stackPanelVert.Children[0]).Children.OfType<Label>().First().Content);
					if(!isSetupMode) {
						ctrlEFormFill.FillFieldsFromControls();
					}
					Assert.AreEqual(layout,listEFormFields[0].ValueLabel);
				}
				EForm eForm=new EForm { PatNum=EFormPrintDb.PatNum,FormType=EnumEFormType.PatientForm,ListEFormFields=new List<EFormField> { Field(EnumEFormFieldType.MedicationList,layout) } };
				EForms.TranslateFields(eForm,"");
				EFormFiller.FillFields(eForm);
				Assert.AreEqual(layout,eForm.ListEFormFields[0].ValueLabel);
				return true;
			});
		}

		///<summary>Whatever keeps a form from being laid out, its window closes.</summary>
		[TestMethod]
		public void AFormThatWasNotLaidOut_CanBeClosed() {
			StaRunner.Run(() => {
				FrmEFormFillEdit frmEFormFillEdit=new FrmEFormFillEdit { EFormCur=new EForm { ListEFormFields=new List<EFormField> { Field(EnumEFormFieldType.SigBox,"Signature") } } };
				typeof(FrmEFormFillEdit).GetMethod("FrmEFormFillEdit_FormClosing",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(frmEFormFillEdit,new object[] { frmEFormFillEdit,new CancelEventArgs() });
				return true;
			});
		}
	}
}

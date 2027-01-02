// What the patient's eForms say of allergies, problems and medications and somebody still has to look at: a link above each list, which opens the form. The list moves down for it, and back when nothing waits any more.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness.Api.Clinical;

namespace OpenPmsDental {
	public partial class FormMedical {
		private readonly Dictionary<HealthWaitingKind,LinkLabel> _dictLinksWaiting=new Dictionary<HealthWaitingKind,LinkLabel>();

		private void ShowHealthWaiting() {
			ShowHealthWaiting(HealthWaitingKind.Medications,gridMeds);
			ShowHealthWaiting(HealthWaitingKind.Problems,gridDiseases);
			ShowHealthWaiting(HealthWaitingKind.Allergies,gridAllergies);
		}

		private void ShowHealthWaiting(HealthWaitingKind healthWaitingKind,GridOD gridOD) {
			List<HealthWaitingLine> listLines=_medicalHistoryData?.GetHealthWaiting(healthWaitingKind)??new List<HealthWaitingLine>();
			int heightBefore=0;
			if(_dictLinksWaiting.TryGetValue(healthWaitingKind,out LinkLabel? linkLabel)) {
				heightBefore=linkLabel.Height+LayoutManager.Scale(4);
				linkLabel.Parent?.Controls.Remove(linkLabel);
				linkLabel.Dispose();
				_dictLinksWaiting.Remove(healthWaitingKind);
			}
			int height=0;
			if(listLines.Count>0) {
				linkLabel=new LinkLabel { Name="linkWaiting"+healthWaitingKind,Text=string.Join("\n",listLines.Select(x => x.Text)),Font=gridOD.Parent!.Font,AutoSize=false,UseMnemonic=false,
					Anchor=AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
				linkLabel.Links.Clear();
				int start=0;
				foreach(HealthWaitingLine healthWaitingLine in listLines) {
					if(healthWaitingLine.EFormNum!=0) {
						linkLabel.Links.Add(start,healthWaitingLine.Text.Length,healthWaitingLine.EFormNum);
					}
					start+=healthWaitingLine.Text.Length+1;
				}
				linkLabel.LinkClicked+=linkWaiting_LinkClicked;
				linkLabel.Bounds=new Rectangle(gridOD.Left,gridOD.Top-heightBefore,gridOD.Width,linkLabel.GetPreferredSize(new Size(gridOD.Width,0)).Height);
				height=linkLabel.Height+LayoutManager.Scale(4);
				LayoutManager.Add(linkLabel,gridOD.Parent);
				_dictLinksWaiting.Add(healthWaitingKind,linkLabel);
			}
			if(height!=heightBefore) {
				LayoutManager.Move(gridOD,new Rectangle(gridOD.Left,gridOD.Top+height-heightBefore,gridOD.Width,gridOD.Height-height+heightBefore));
			}
		}

		private void linkWaiting_LinkClicked(object? sender,LinkLabelLinkClickedEventArgs e) {
			if(!(e.Link?.LinkData is long eFormNum)) {
				return;
			}
			using IDisposable? scope=Reads_Saves();
			HealthWaitingL.OpenForm(eFormNum);
			_windowReads?.AskAgain(isAnew:false);
		}
	}
}

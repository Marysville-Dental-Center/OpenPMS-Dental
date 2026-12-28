// READS-TASKS, piece B7 (docs/port-notes/READS-RECALLS.md, section 6): the Email Inbox read through the OpenPMS API: one box at a time, the newest messages first, which then follow the events; every search is
// the API's, and new mail is fetched after the box is shown. Off in this build, where RefreshInboxEmailList and RefreshSentEmailList read. The rows are drawn by the same code either way.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Email;
using EmailAddress=OpenPmsDentalBusiness.EmailAddress;
using EmailMessage=OpenPmsDentalBusiness.EmailMessage;

namespace OpenPmsDental {
	public partial class FormEmailInbox {
		///<summary>One box as it was asked for.</summary>
		private sealed class MailboxScreen {
			public readonly MailboxQuestion Question;
			public ApiScreenRefresh<MailboxAnswer>? Refresh;
			public MailboxAnswer? Answer;
			public bool IsWithoutAnswer;

			public MailboxScreen(MailboxQuestion mailboxQuestion) {
				Question=mailboxQuestion;
			}

			///<summary>The same messages, more or fewer of them.</summary>
			public bool IsSameList(MailboxQuestion mailboxQuestion) {
				MailboxQuestion mailboxQuestionAsMany=Question.Copy();
				mailboxQuestionAsMany.Count=mailboxQuestion.Count;
				return mailboxQuestionAsMany.IsSame(mailboxQuestion);
			}
		}

		///<summary>The one that follows the events. The other box keeps what it showed until its tab is chosen again.</summary>
		private MailboxScreen? _mailboxScreen;
		private MailboxScreen? _mailboxScreenInbox;
		private MailboxScreen? _mailboxScreenSent;
		///<summary>What is searched for, and the days: as they were when somebody clicked, not while they are typed.</summary>
		private MailboxQuestion _mailboxQuestionSearch=new MailboxQuestion();
		private int _countMailbox=MailboxQuestion.CountPage;
		private readonly HashSet<long> _hashSetEmailAddressNumsFetching=new HashSet<long>();
		private UI.Button? _butShowMore;

		#region What is asked
		///<summary>On opening, Search, Clear, Refresh and another address.</summary>
		private void Reads_TakeSearch() {
			MailboxQuestion mailboxQuestion=new MailboxQuestion { DateStart=PIn.Date(textDateFrom.Text),DateEnd=PIn.Date(textDateTo.Text) };//MinValue if empty or invalid
			if(_isSearching) {
				mailboxQuestion.Text=textSearchBody.Text;
				mailboxQuestion.Address=textSearchEmail.Text;
				mailboxQuestion.PatNum=_patNum;
				mailboxQuestion.HasAttachments=checkSearchAttach.Checked;
			}
			_mailboxQuestionSearch=mailboxQuestion;
			_countMailbox=MailboxQuestion.CountPage;
		}

		private MailboxQuestion Reads_GetQuestion(bool isSent) {
			MailboxQuestion mailboxQuestion=_mailboxQuestionSearch.Copy();
			mailboxQuestion.EmailAddressNum=GetSelectedAddress().EmailAddressNum;
			mailboxQuestion.IsSent=isSent;
			mailboxQuestion.WithHidden=checkShowHiddenEmails.Checked;
			mailboxQuestion.Count=_countMailbox;
			if(!isSent) {
				return mailboxQuestion;
			}
			List<EmailMessageSource> listSources=listManualMessageSource.GetListSelected<EmailMessageSource>().Concat(listAutomatedMessageSource.GetListSelected<EmailMessageSource>()).Distinct().ToList();
			bool isEverySource=listSources.Count==listManualMessageSource.Items.Count+listAutomatedMessageSource.Items.Count;
			mailboxQuestion.WithFailed=checkShowFailedSent.Checked;
			mailboxQuestion.MsgTypes=isEverySource || listSources.Count==0 ? null : string.Join(",",listSources);//none chosen: the grid shows none
			return mailboxQuestion;
		}

		///<summary>For FillGridInbox and FillGridSent. The same question again asks nothing: what is shown follows the events.</summary>
		private void Reads_Ask(bool isSent) {
			_isRefreshInbox=false;
			_isRefreshSent=false;
			_listEmailMessagesInbox??=new List<EmailMessage>();
			_listEmailMessagesSent??=new List<EmailMessage>();
			if(_hasClosed || !IsHandleCreated || isSent!=(GetActiveMailbox()==MailboxType.Sent) || GetSelectedAddress()==null) {
				return;
			}
			MailboxQuestion mailboxQuestion=Reads_GetQuestion(isSent);
			if(_mailboxScreen!=null && _mailboxScreen.Question.IsSame(mailboxQuestion)) {
				return;
			}
			_mailboxScreen?.Refresh?.Dispose();
			MailboxScreen mailboxScreen=new MailboxScreen(mailboxQuestion);
			MailboxScreen? mailboxScreenWas=isSent ? _mailboxScreenSent : _mailboxScreenInbox;
			if(mailboxScreenWas!=null && mailboxScreenWas.IsSameList(mailboxQuestion)) {
				mailboxScreen.Answer=mailboxScreenWas.Answer;//until its own comes
			}
			mailboxScreen.Refresh=MailboxReads.Create(mailboxQuestion,Security.CurUser.UserNum,x => Reads_Draw(mailboxScreen,x),x => BeginInvoke(x),x => Reads_TellNoAnswer(mailboxScreen,x),TimeProvider.System);
			_mailboxScreen=mailboxScreen;
			Reads_Keep(mailboxScreen);
			mailboxScreen.Refresh.Start();
		}

		private void Reads_Keep(MailboxScreen mailboxScreen) {
			List<EmailMessage> listEmailMessages=(mailboxScreen.Answer?.Messages??Array.Empty<EmailMessage>()).Select(x => x.Copy()).ToList();//the window changes them before it saves
			if(mailboxScreen.Question.IsSent) {
				_mailboxScreenSent=mailboxScreen;
				_listEmailMessagesSent=listEmailMessages;
			}
			else {
				_mailboxScreenInbox=mailboxScreen;
				_listEmailMessagesInbox=listEmailMessages;
			}
		}

		///<summary>Somebody clicked Refresh, or Search with the same words again.</summary>
		private void Reads_AskAnew() {
			MailboxScreen? mailboxScreenWas=_mailboxScreen;
			Reads_TakeSearch();
			FillInboxOrSent();
			if(_mailboxScreen==mailboxScreenWas) {
				_mailboxScreen?.Refresh!.Refresh();
			}
		}

		///<summary>For the saves made here: they answer with the box that is shown. Null when nothing is open or read.</summary>
		private ApiSaveScope? Reads_BeginSave() {
			return ApiSaveScope.For(_mailboxScreen?.Refresh);
		}

		private void Reads_Close() {
			_screenLoaderPreview?.Dispose();
			_screenLoaderOpen?.Dispose();
			_mailboxScreen?.Refresh?.Dispose();
			_mailboxScreen=null;
		}
		#endregion What is asked

		#region What came
		private void Reads_Draw(MailboxScreen mailboxScreen,MailboxAnswer mailboxAnswer) {
			if(_mailboxScreen!=mailboxScreen || _hasClosed) {
				return;
			}
			mailboxScreen.Answer=mailboxAnswer;
			mailboxScreen.IsWithoutAnswer=false;
			Reads_Keep(mailboxScreen);
			FillInboxOrSent();
		}

		///<summary>On any thread.</summary>
		private void Reads_TellNoAnswer(MailboxScreen mailboxScreen,Exception exception) {
			ApiLog.Write("Email Inbox: no answer: "+(exception is ApiException apiException ? apiException.ToLogLine() : exception.GetType().Name));
			try {
				BeginInvoke(() => {
					if(_mailboxScreen!=mailboxScreen || _hasClosed) {
						return;
					}
					mailboxScreen.IsWithoutAnswer=true;
					Reads_ShowState(mailboxScreen.Question.IsSent);
				});
			}
			catch(InvalidOperationException) {
				ApiLog.Write("Email Inbox: it was closed before it could say that nothing came.");
			}
		}

		private MailboxAnswer? Reads_GetAnswer(bool isSent) => (isSent ? _mailboxScreenSent : _mailboxScreenInbox)?.Answer;

		///<summary>The title of the grid says what is not there yet; Show More is there when the box has more.</summary>
		private void Reads_ShowState(bool isSent) {
			MailboxScreen? mailboxScreen=isSent ? _mailboxScreenSent : _mailboxScreenInbox;
			GridOD grid=isSent ? gridSent : gridInbox;
			string title=Lan.g(this,isSent ? "Sent Messages" : "Inbox");
			if(_isSearching) {
				title=Lan.g(this,isSent ? "Currently Searching - Sent Messages" : "Currently Searching - Inbox");
			}
			if(mailboxScreen!=null && mailboxScreen==_mailboxScreen) {
				if(mailboxScreen.IsWithoutAnswer) {
					title+=" "+Lan.g(this,mailboxScreen.Answer==null ? "(could not be read)" : "(not up to date)");
				}
				else if(mailboxScreen.Answer==null) {
					title+=" "+Lan.g(this,"(loading...)");
				}
				else if(mailboxScreen.Answer.HasMore) {
					title+=" "+string.Format(Lan.g(this,"(the newest {0})"),mailboxScreen.Answer.Messages.Count);
				}
			}
			grid.Title=title;
			if(isSent!=(GetActiveMailbox()==MailboxType.Sent)) {
				return;
			}
			bool canShowMore=mailboxScreen?.Answer?.HasMore==true && _countMailbox<MailboxQuestion.CountMax;
			if(_butShowMore==null) {
				if(!canShowMore) {
					return;
				}
				_butShowMore=new UI.Button { Name="butShowMore",Text=Lan.g(this,"Show More"),Anchor=AnchorStyles.Bottom|AnchorStyles.Left,
					Font=butDelete.Font };//LayoutManager.Add takes a font that is scaled already
				_butShowMore.Bounds=new System.Drawing.Rectangle(butDelete.Right+LayoutManager.Scale(8),butDelete.Top,LayoutManager.Scale(92),butDelete.Height);
				_butShowMore.Click+=(sender,e) => {
					_countMailbox=Math.Min(_countMailbox+MailboxQuestion.CountPage,MailboxQuestion.CountMax);
					FillInboxOrSent();
				};
				LayoutManager.Add(_butShowMore,this);
			}
			_butShowMore.Visible=canShowMore;
		}
		#endregion What came

		#region One message
		private ScreenLoader<EmailMessage?>? _screenLoaderPreview;
		private ScreenLoader<EmailMessage?>? _screenLoaderOpen;

		///<summary>Marked as read after it is shown.</summary>
		private void Reads_ShowPreview(EmailMessage emailMessageRow,bool isSigClicked) {
			bool isInbox=GetActiveMailbox()==MailboxType.Inbox;
			_screenLoaderPreview??=new ScreenLoader<EmailMessage?>(System.Threading.SynchronizationContext.Current!);
			_screenLoaderPreview.Start(x => MessageReads.ReadAsync(emailMessageRow,x),
				emailMessage => {
					if(emailMessage==null) {
						Reads_TellDeleted();
						return;
					}
					int index=GetActiveGrid().GetSelectedIndex();
					if(isInbox!=(GetActiveMailbox()==MailboxType.Inbox) || GetActiveGrid().SelectedIndices.Length!=1 || ((EmailMessage)GetActiveGrid().ListGridRows[index].Tag).EmailMessageNum!=emailMessage.EmailMessageNum) {
						return;//another one was chosen meanwhile
					}
					(isInbox ? splitContainerInbox : splitContainerSent).Panel2Collapsed=false;
					EmailPreviewControl emailPreviewControl=isInbox ? emailPreviewControlInbox : emailPreviewControlSent;
					emailPreviewControl.EmailAddressPreview=GetSelectedAddress();
					emailPreviewControl.LoadEmailMessage(emailMessage);
					if(isInbox) {
						using ApiSaveScope? apiSaveScope=Reads_BeginSave();
						EmailSaveL.TrySave(this,() => emailMessage.SentOrReceived=EmailMessages.UpdateSentOrReceivedRead(emailMessage));
					}
					if(isSigClicked) {
						ShowSignature(emailMessage);
					}
				},
				Reads_TellNotRead);
		}

		///<summary>For a window of its own: Edit Email Message, a reply, a forward.</summary>
		private void Reads_Open(EmailMessage emailMessageRow,Action<EmailMessage> actionOpen) {
			_screenLoaderOpen??=new ScreenLoader<EmailMessage?>(System.Threading.SynchronizationContext.Current!);
			_screenLoaderOpen.Start(x => MessageReads.ReadAsync(emailMessageRow,x),
				emailMessage => {
					if(emailMessage==null) {
						Reads_TellDeleted();
						return;
					}
					actionOpen(emailMessage);
				},
				Reads_TellNotRead);
		}

		private void Reads_TellDeleted() {
			MsgBox.Show(this,"Email has been deleted.");
			Reads_AskAnew();
		}

		private void Reads_TellNotRead(Exception exception) {
			ApiLog.Write("Email Inbox: a message could not be read: "+(exception is ApiException apiException ? apiException.ToLogLine() : exception.GetType().Name));
			MsgBox.Show(this,"This could not be read. Please try again.");
		}
		#endregion One message

		#region New mail
		///<summary>After the box is shown, without waiting; what came is told by the events. A failure is told once for each address, as ReceiveNewMail does.</summary>
		private void Reads_FetchNewMail(EmailAddress emailAddress) {
			if((!IsOAuthDownloadAddress(emailAddress) && !EmailAddresses.IsPop3DownloadAddress(emailAddress)) || !_hashSetEmailAddressNumsFetching.Add(emailAddress.EmailAddressNum)) {
				return;
			}
			System.Threading.Tasks.Task.Run(() => {
				Exception? exception=null;
				try {
					EmailMessages.ReceiveFromInbox(emailAddress);
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException)) {
					exception=ex;
				}
				try {
					BeginInvoke(() => {
						_hashSetEmailAddressNumsFetching.Remove(emailAddress.EmailAddressNum);
						if(_hasClosed) {
							return;
						}
						if(MailboxReads.FuncGetEvents()==null && _mailboxScreen!=null) {
							_mailboxScreen.Refresh!.Freshness.RequireAnew(ApiFreshnessReason.ChangedWithoutEvent);
							_mailboxScreen.Refresh.Check();
						}
						TellDownloadFailed(emailAddress,exception);
					});
				}
				catch(InvalidOperationException) {
					ApiLog.Write("Email Inbox: it was closed while new mail was fetched.");
				}
			});
		}
		#endregion New mail
	}
}

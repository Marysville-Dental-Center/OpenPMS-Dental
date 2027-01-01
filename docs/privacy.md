# Privacy statement

**Open PMS - Dental does not transfer any information to other networked systems unless specifically requested by the user or the person
installing or operating it.** What that means in practice:

## Nothing phones home

- Patient data, images and documents stay on the practice's own server, in its own network.
- The program sends no usage statistics, telemetry, licence checks or update checks to the project, to Open Dental Software or to anyone
  else. The project runs no server the program talks to. Tests check on every run that nothing calls Open Dental's servers
  ([NoHqTests](../NoHqTests/)).
- Crash reports and the program's logs are text files on the computer; nothing uploads them ([where they are, and what is in them](admin/when-a-computer-does-not-connect.md#where-the-program-writes-things-down)).
  A practice can name a folder of its own for copies of the crash reports, which leave out what could name a patient ([Collect the crash reports](how-to/collect-crash-reports.md)); none is set as shipped.

## The practice's own systems

The program connects to the systems the practice sets up and names: the OpenPMS API on the practice's own server
([Set up the OpenPMS API](how-to/set-up-the-openpms-api.md)), its Windows domain when somebody signs in, its update server (one of its own computers;
updates never come from the internet), the shared folders that it names, and its phone system for the softphone.

## Integrations, only when the practice turns them on

Every link to an outside service ships turned off: clearinghouses and payers' services, e-prescribing, card and payment processors,
patient financing, e-mail providers, address checks, postcards and other vendors' services. Its buttons, menus and background work appear
only after the practice turns it on with its own account. Then the program, or the practice's OpenPMS API server, sends that service what the task needs, straight from the
practice's computers to the vendor, and the vendor's own privacy policy applies. Which services to use, and the agreements with them, are
the practice's decision.

Drafts are one of these, with the practice's OpenPMS API in between: once turned on, and when a user asks for one, the API sends the text of that dictation,
or for a claim narrative, a referral letter or a visit summary the chart's notes, procedures and readings the user ticked, to its language model provider, with the patient's name, birth date, numbers and address taken out. For a user who chose to see a summary or a filled
template first (**Show first**, As Dictated unless they change it), the text of each dictation is sent by itself as soon as it is ready, without another press; so is the
text of a treatment, next steps, a lab case or medical history dictated in the Chart, Edit Lab Case or Medical, since what is made of it is a draft. The program itself does not
talk to the provider ([Set up dictation](how-to/set-up-dictation.md#6-turn-on-drafts)).

A dictation, and a visit recorded with everyone's consent once the practice has turned that on, is written out on a computer of the practice, and its recording never leaves the practice: it is
deleted when its note is saved, when it is thrown away, or after the days the practice sets. The text of a recorded visit goes to the language model provider as a draft's does. A
recording that not everyone agreed to is deleted at once and is sent nowhere ([Record a visit](how-to/record-a-visit.md)).

## Third-party components

- **Microsoft Edge WebView2 Runtime**, a Windows component, shows web pages in some windows when a user opens them (an integration's page,
  for example). Microsoft's privacy statement covers it.
- **The setup** downloads Microsoft's Visual C++ installer only when the person installing chooses that (`/PREREQS=download`, or Download
  on the setup's page); otherwise it downloads nothing.
- **`connect.cmd`,** which connects a computer with the practice's server, downloads the same installer from Microsoft by itself, when
  the runtime is missing or too old and the file is not in its folder.
- The program's other libraries ([THIRD-PARTY-NOTICES.txt](../THIRD-PARTY-NOTICES.txt)) send nothing on their own.

## The project site and GitHub

The project site (GitHub Pages) counts visits with Google Analytics. The repository, its releases and its issues are on GitHub, under
GitHub's privacy statement. Neither is part of the program.

See also the [code signing policy](code-signing-policy.md).

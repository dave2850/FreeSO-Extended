using FSO.Client.UI.Controls;
using FSO.Client.UI.Framework;
using FSO.Common;
using FSO.Common.Utils;
using FSO.Server.Clients;
using Ninject;
using System;
using System.Collections.Generic;

namespace FSO.Client.UI.Panels
{
    /// <summary>
    /// Lets the user create an account on the server they would be logging in to.
    /// </summary>
    public class UIRegisterDialog : UIDialog
    {
        /// <summary>
        /// Maps error codes from the registration API to string IDs in table f128.
        /// </summary>
        private static readonly Dictionary<string, string> ErrorStrings = new Dictionary<string, string>()
        {
            { "user_short", "20" },
            { "user_long", "21" },
            { "user_invalid", "22" },
            { "pass_required", "23" },
            { "email_invalid", "24" },
            { "user_exists", "25" },
            { "registrations_too_frequent", "26" },
            { "ip_banned", "27" },
            { "missing_confirmation_token", "28" },
            { "key_wrong", "29" }
        };

        private UITextEdit TxtUsername;
        private UITextEdit TxtEmail;
        private UITextEdit TxtPassword;
        private UITextEdit TxtConfirm;
        private UIButton RegisterButton;
        private UIButton CancelButton;

        private Action<string> OnClose;
        private bool Pending;

        /// <param name="onClose">Called when the dialog closes, with the new account's username, or null if cancelled.</param>
        public UIRegisterDialog(Action<string> onClose)
            : base(UIDialogStyle.Standard, true)
        {
            OnClose = onClose;
            Caption = GameFacade.Strings.GetString("f128", "2");
            Opacity = 0.9f;

            SetSize(350, 337);

            //limits match the server, database and login dialog, respectively.
            TxtUsername = AddField("3", 50, 24, false);
            TxtEmail = AddField("4", 106, 120, false);
            TxtPassword = AddField("5", 162, 64, true);
            TxtConfirm = AddField("6", 218, 64, true);

            var fields = new UITextEdit[] { TxtUsername, TxtEmail, TxtPassword, TxtConfirm };
            for (int i = 0; i < fields.Length; i++)
            {
                var next = fields[(i + 1) % fields.Length];
                var previous = fields[(i + fields.Length - 1) % fields.Length];
                fields[i].OnTabPress += (elem) => FocusNextUpdate(next);
                fields[i].OnShiftTabPress += (elem) => FocusNextUpdate(previous);
                fields[i].OnEnterPress += (elem) => Submit();
            }

            RegisterButton = new UIButton
            {
                X = 70,
                Y = 282,
                Width = 100,
                ID = "RegisterButton",
                Caption = GameFacade.Strings.GetString("f128", "1")
            };
            RegisterButton.OnButtonClick += (btn) => Submit();
            Add(RegisterButton);

            CancelButton = new UIButton
            {
                X = 180,
                Y = 282,
                Width = 100,
                ID = "CancelButton",
                Caption = GameFacade.Strings.GetString("f128", "7")
            };
            CancelButton.OnButtonClick += (btn) => Close(null);
            Add(CancelButton);

            if (!FSOEnvironment.SoftwareKeyboard) GameFacade.Screens.inputManager.SetFocus(TxtUsername);
        }

        private UITextEdit AddField(string captionID, int y, int maxChars, bool password)
        {
            Add(new UILabel
            {
                Caption = GameFacade.Strings.GetString("f128", captionID),
                X = 24,
                Y = y
            });

            var field = UITextEdit.CreateTextBox();
            field.X = 20;
            field.Y = y + 22;
            field.MaxChars = maxChars;
            field.SetSize(310, 27);
            field.Password = password;
            Add(field);
            return field;
        }

        /// <summary>
        /// Fields update in order, so changing focus immediately would let the next field handle the same tab press.
        /// </summary>
        private void FocusNextUpdate(UITextEdit field)
        {
            GameThread.NextUpdate(x =>
            {
                if (Parent != null) GameFacade.Screens.inputManager.SetFocus(field);
            });
        }

        private void Submit()
        {
            if (Pending) return;

            //stop the fields from handling input while waiting, or while an alert is open.
            GameFacade.Screens.inputManager.SetFocus(null);

            var username = TxtUsername.CurrentText.Trim();
            var email = TxtEmail.CurrentText.Trim();
            var password = TxtPassword.CurrentText;

            if (username.Length == 0 || email.Length == 0 || password.Length == 0)
            {
                ShowError(GameFacade.Strings.GetString("f128", "11"));
                return;
            }

            if (password != TxtConfirm.CurrentText)
            {
                ShowError(GameFacade.Strings.GetString("f128", "12"));
                return;
            }

            SetPending(true);

            //register with the same server that we log in to.
            var api = new ApiClient(FSOFacade.Kernel.Get<AuthClient>().BaseUrl);
            api.Register(username, email, password, OnResponse);
        }

        private void OnResponse(ApiRegistrationResult result)
        {
            if (Parent == null) return; //the login screen was closed while we were waiting.
            SetPending(false);

            if (result.Success)
            {
                Close(result.username);
                UIAlert.Alert(GameFacade.Strings.GetString("f128", "8"),
                    GameFacade.Strings.GetString("f128", "9", new string[] { result.username }), true);
                return;
            }

            var code = result.ErrorCode;
            string stringID;
            if (string.IsNullOrEmpty(code)) ShowError(GameFacade.Strings.GetString("f128", "13"));
            else if (ErrorStrings.TryGetValue(code, out stringID)) ShowError(GameFacade.Strings.GetString("f128", stringID));
            else ShowError(GameFacade.Strings.GetString("f128", "14", new string[] { code }));
        }

        private void SetPending(bool pending)
        {
            Pending = pending;
            RegisterButton.Disabled = pending;
            CancelButton.Disabled = pending;
        }

        private void ShowError(string message)
        {
            UIAlert.Alert(GameFacade.Strings.GetString("f128", "10"), message, true);
        }

        private void Close(string username)
        {
            UIScreen.RemoveDialog(this);
            OnClose(username);
        }
    }
}

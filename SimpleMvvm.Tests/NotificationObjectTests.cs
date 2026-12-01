using Microsoft.VisualStudio.TestTools.UnitTesting;
using Mzying2001.SimpleMvvm;
using System.Collections.Generic;
using System.ComponentModel;

namespace SimpleMvvm.Tests
{
    [TestClass]
    public class NotificationObjectTests
    {
        [TestMethod]
        public void PropertyUpdateNotifiesWithInferredNameAndUpdatedValue()
        {
            var model = new NotifyingModel();
            var names = new List<string>();
            var values = new List<string>();
            INotifyPropertyChanged notifications = model;
            notifications.PropertyChanged += (sender, args) =>
            {
                Assert.AreSame(model, sender);
                names.Add(args.PropertyName);
                values.Add(model.Value);
            };

            model.Value = "first";
            model.Value = new string(new[] { 'f', 'i', 'r', 's', 't' });
            model.Value = null;

            CollectionAssert.AreEqual(new[] { nameof(NotifyingModel.Value), nameof(NotifyingModel.Value) }, names);
            CollectionAssert.AreEqual(new[] { "first", null }, values);
        }

        [TestMethod]
        public void UpdateReturnsWhetherItChangedTheValueAndCanForceNotification()
        {
            var model = new NotifyingModel();
            var names = new List<string>();
            var values = new List<string>();
            model.PropertyChanged += (sender, args) =>
            {
                names.Add(args.PropertyName);
                values.Add(model.Value);
            };

            Assert.IsFalse(model.Update(null, false));
            Assert.IsTrue(model.Update("value", false));
            Assert.IsFalse(model.Update("value", false));
            Assert.IsTrue(model.Update("value", true));

            CollectionAssert.AreEqual(new[] { "ExplicitName", "ExplicitName" }, names);
            CollectionAssert.AreEqual(new[] { "value", "value" }, values);
        }

        [TestMethod]
        public void RaisePropertyChangedSupportsInferredNamesAndCustomSenders()
        {
            var model = new NotifyingModel();
            var customSender = new object();
            var senders = new List<object>();
            var names = new List<string>();
            model.PropertyChanged += (sender, args) =>
            {
                senders.Add(sender);
                names.Add(args.PropertyName);
            };

            model.Notify();
            model.Notify(customSender, "Other");

            CollectionAssert.AreEqual(new[] { model, customSender }, senders);
            CollectionAssert.AreEqual(new[] { nameof(NotifyingModel.Notify), "Other" }, names);
        }

        private sealed class NotifyingModel : NotificationObject
        {
            private string _value;

            public string Value
            {
                get => _value;
                set => UpdateValue(ref _value, value);
            }

            public bool Update(string value, bool force)
            {
                return UpdateValue(ref _value, value, force, "ExplicitName");
            }

            public void Notify()
            {
                RaisePropertyChanged();
            }

            public void Notify(object sender, string propertyName)
            {
                RaisePropertyChanged(sender, propertyName);
            }
        }
    }
}

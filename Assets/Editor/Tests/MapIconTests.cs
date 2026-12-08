using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace UniCom.Prototype.Tests
{
    // Checks the map icon settings file, so a typing slip or a missing image is caught here.
    public sealed class MapIconTests
    {
        [Test]
        public void EveryIconHasItsImageAndColour()
        {
            var settings = MapIconLibrary.Load();
            Assert.IsNotNull(settings, "icons.json is missing");
            var colours = settings.colors.Select(colour => colour.name).ToArray();
            foreach (var colour in settings.colors)
                Assert.IsTrue(ColorUtility.TryParseHtmlString(colour.hex, out _), "Unreadable colour: " + colour.name);
            foreach (var icon in settings.icons)
            {
                Assert.IsNotNull(Resources.Load<Texture2D>(MapIconLibrary.Folder + icon.image), icon.id + " names a missing image: " + icon.image);
                Assert.IsTrue(colours.Contains(icon.color), icon.id + " names a missing colour: " + icon.color);
            }
            Assert.IsTrue(settings.icons.Any(icon => icon.id == MapIconLibrary.DefaultId), "There is no default icon entry");
        }

        [Test]
        public void EveryShipNamesAnIconThatExists()
        {
            var ids = MapIconLibrary.Load().icons.Select(icon => icon.id).ToArray();
            foreach (var file in Resources.LoadAll<TextAsset>(ShipCatalogue.DefinitionFolder))
            {
                string icon = ShipDefinition.Resolve(file.name).mapIcon;
                Assert.IsTrue(ids.Contains(icon), file.name + " has no map icon, or names a missing one: " + icon);
            }
        }
    }
}

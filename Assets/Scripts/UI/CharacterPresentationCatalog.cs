using UnityEngine;

namespace Abyss.UI
{
        public sealed class CharacterPresentation
        {
            public readonly string name;
            public readonly string origin;
            public readonly string epithet;
            public readonly string story;
            public readonly string[] traitNames;
            public readonly string[] traitDescriptions;
            public readonly int iconOffset;

            public CharacterPresentation(string name, string origin, string epithet, string story,
                string trait1, string description1, string trait2, string description2, int iconOffset)
            {
                this.name = name;
                this.origin = origin;
                this.epithet = epithet;
                this.story = story;
                traitNames = new[] { trait1, trait2 };
                traitDescriptions = new[] { description1, description2 };
                this.iconOffset = iconOffset;
            }
        }

    public static class CharacterPresentationCatalog
    {
        private const int TraitsPerCharacter = 2;
        private static readonly CharacterPresentation Aldric = new CharacterPresentation(
            "Aldric",
            "Former garrison soldier",
            "Deserter of the Desert Garrison",
            "Aldric once served in a desert garrison. When the wells ran dry and the soldiers stopped receiving their pay, he left the service to seek adventure.",
            "Fortitude", "+10% maximum HP.",
            "One Against All", "Reduce direct enemy damage by 5% per additional visible hostile enemy within 4 tiles (after the first), up to 20%.",
            0 * TraitsPerCharacter);

        private static readonly CharacterPresentation Gareth = new CharacterPresentation(
            "Gareth",
            "Woodland hunter",
            "Hunter Far from the Forest",
            "Gareth grew up in a woodland settlement and earned his living hunting. When slimes drove the animals out of the forest, he lost his livelihood and set out on a new path.",
            "Hunter's Instinct", "+1 vision tile. Eligible ordinary monsters have an additional 15 percentage point food drop chance.",
            "Know Your Enemy", "+0.6% damage against a monster family per kill of that family, up to +15% at 25 kills.",
            1 * TraitsPerCharacter);

        private static readonly CharacterPresentation Elias = new CharacterPresentation(
            "Elias",
            "Scholar of magic",
            "Scholar in Search of Truth",
            "Elias studied magic at a northern monastery. When its library closed for lack of funds, he set out to find ancient knowledge and the means to continue his research.",
            "Mana Economy", "Every third paid Mage skill costs 50% less MP.",
            "Alchemy Knowledge", "Potions restore 25% more and cost 20% less to buy.",
            2 * TraitsPerCharacter);

        private static readonly CharacterPresentation Raven = new CharacterPresentation(
            "Raven",
            "Treasure seeker",
            "Treasure Hunter of the Abandoned Mines",
            "Raven grew up among crystal mines and learned the art of thievery. When the deposits ran dry, Raven set out in search of treasure.",
            "Treasure Instinct", "+25% ore drop chance.",
            "Merchant's Eye", "Items sell for 15% more.",
            3 * TraitsPerCharacter);

        public static CharacterPresentation Get(PlayerClassDefinition definition)
        {
            if (definition == null)
                return null;

            switch (definition.classId)
            {
                case SkillClass.Warrior: return Aldric;
                case SkillClass.Archer: return Gareth;
                case SkillClass.Mage: return Elias;
                case SkillClass.Rogue: return Raven;
                default: return null;
            }
        }

    }
}

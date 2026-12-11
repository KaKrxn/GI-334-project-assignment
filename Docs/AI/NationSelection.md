# European nation selection

Each of the five European expedition profiles shows historical context, two game bonuses, and one playable starting unit. The starting gold bonus is granted on a new campaign. Production and storage bonuses apply by faction, including after load. The starting variant replaces the normal soldier or starting ship, so the expedition still has one ship and two passengers. The variant does not appear in generic recruitment. Older saves keep their original unit roster and treasury.

| Nation | Starting gold bonus | Ongoing bonus | Starting variant |
| --- | ---: | --- | --- |
| England | +150 | +1 Hammer per staffed Carpenter per turn, subject to lumber | Company Pioneer, 120 tools and 4 movement |
| France | +100 | +1 Fur from each worked tile with positive Fur output | Coureur des Bois, doubles base Fur output and has 4 movement |
| Spain | +100 | +1 Silver from each worked tile with positive Silver output | Expedition Veteran, 6 strength |
| Netherlands | +200 | +25 warehouse capacity per good | Dutch Fluyt, 6 holds |
| Portugal | +100 | +1 Sugar from each worked tile with positive Sugar output | Atlantic Caravel, 6 movement and 2 sight |

## Historical context and portrait artwork

The bonus values and unit statistics are game design. The portraits in the game are historical artworks or historical depictions. The unit icons reuse the project's existing sprites.

- John Smith and Jamestown draw on [National Park Service history](https://www.nps.gov/articles/000/john-smith-voyages.htm). The [National Park Service portrait](https://home.nps.gov/people/john-smith.htm) credits the engraving to Simon van de Passe.
- Samuel de Champlain and the St. Lawrence fur trade draw on [Parks Canada](https://parks.canada.ca/lhn-nhs/qc/fortchambly/culture/histoire-history/site/samuel-de-champlain). The [engraving detail](https://commons.wikimedia.org/wiki/File:Samchamprifle.jpg) depicts Champlain in an illustration published in 1613. The [Dictionary of Canadian Biography](https://www.biographi.ca/en/bio/115?revision_id=6242) notes the lack of a verified portrait.
- Hernán Cortés and mining in New Spain draw on the [Library of Congress](https://loc.gov/exhibits/exploring-the-early-americas/cortes-and-the-aztecs.html) and [UNESCO's Zacatecas entry](https://whc.unesco.org/en/list/676). [The Prado portrait copy](https://commons.wikimedia.org/wiki/File:Hern%C3%A1n_Cort%C3%A9s_(Museo_del_Prado).jpg) is by José Salomé Pina.
- Petrus Stuyvesant and Dutch Atlantic commerce draw on the [National Park Service](https://www.nps.gov/mava/learn/historyculture/new-netherland.htm) and [Museum Kaap Skil](https://kaapskil.nl/en/discover/collection-highlights/fluyt-ship-cross-section/). [The New York Historical portrait](https://commons.wikimedia.org/wiki/File:Peter_Stuyvesant.jpg) is attributed to Hendrick Couturier.
- Pedro Álvares Cabral and Portuguese Brazil draw on the [Smithsonian National Museum of Asian Art](https://asia.si.edu/whats-on/exhibitions/encompassing-the-globe-portugal-and-the-world-in-the-16th-and-17th-centuries/). [The Cabral engraving](https://commons.wikimedia.org/wiki/File:Portrait_of_Pedro_Alvares_Cabral.jpg) was drawn by J. da Cunha and engraved by J. Abrantes for an early nineteenth-century publication.

Unity Play Mode verification starts from the request file `Temp/ColonizationNationTest.request` and writes the result to `Temp/ColonizationNationTest.result.txt`. It exercises the live selection and intro screens, bonuses, variant gameplay, and campaign save/load.


using API.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace APITests.Integration
{
    // Yhteinen tietokanta kaikille integraatiotesteille. xUnit luo tämän kerran
    // "Postgres"-kokoelmaa kohden, joten migraatiot ajetaan vain kerran.
    
    // IAsyncLifetime on xUnitin rajapinta, jolla luokalle voi antaa asynkronisen
    // alustuksen (InitializeAsync) ja lopetuksen (DisposeAsync). Tavallinen konstruktori
    // ei voi olla async, mutta tietokantaoperaatiot ovat luonteeltaan asynkronisia
    // Siksi alustus tehdään InitializeAsync-metodissa,
    // jonka xUnit kutsuu ja odottaa (await) automaattisesti ennen ensimmäistä testiä.
    public class PostgresFixture : IAsyncLifetime
    {
        
        
        
        // Miksi const? Arvo on käännösaikainen vakio eikä sitä ole tarkoitus muuttaa
        // ajon aikana. Salasana näkyy tässä selväkielisenä, mikä on hyväksyttävää VAIN
        // siksi, että kyseessä on paikallinen, kertakäyttöinen testikanta. Oikeita
        // tuotannon tunnuksia ei koskaan kirjoiteta lähdekoodiin.
        private const string DefaultConnection =
            "Host=localhost;Port=5432;Database=lainaamo_csharp_test;Username=postgres;Password=salasana";

        // Yhteysmerkkijono valitaan näin:
        //   1. Jos ympäristömuuttuja TEST_DB_CONNECTION on asetettu, käytetään sitä.
        //   2. Muuten käytetään yllä olevaa oletusta.
        
        
         // omalla koneella kanta on "localhost", mutta Docker-kontin sisällä tai
        // CI-palvelimella (esim. GitHub Actions) kanta löytyy eri osoitteesta.
        
        // Ominaisuus on vain luettava ({ get; }), koska yhteyden kohde ei saa vaihtua
        // kesken testiajon.
        public string ConnectionString { get; } =
            Environment.GetEnvironmentVariable("TEST_DB_CONNECTION") ?? DefaultConnection;

        // xUnit kutsuu tätä kerran, ennen kuin yksikään kokoelman testi ajetaan.
        public async Task InitializeAsync()
        {
            // Integraatiotestit tyhjentävät taulut, joten niitä ei saa ajaa kehityskantaa vasten.
            // Tietokannan nimen pitää päättyä _test (esim. lainaamo_test)
            
            // Tämä on turvamekanismi. Jos joku vahingossa asettaa TEST_DB_CONNECTION-muuttujan
            // osoittamaan kehitys- tai tuotantokantaan, ResetDatabaseAsync tyhjentäisi KAIKKI
            // sen taulut. Siksi tarkistetaan ensin kannan nimi ja kieltäydytään jatkamasta,
            // jos se ei näytä testikannalta. On parempi, että testit kaatuvat selkeään
            // virheilmoitukseen kuin että oikea data katoaa.
            
            // NpgsqlConnectionStringBuilder purkaa yhteysmerkkijonon osiin, joten kannan nimeä
            // ei tarvitse etsiä merkkijonosta itse (esim. Split-metodilla), mikä olisi
            // virhealtista. "?? """ varmistaa, ettei Database-arvo ole null.
            //var database = new NpgsqlConnectionStringBuilder(ConnectionString).Database ?? "";
            var database = new NpgsqlConnectionStringBuilder(ConnectionString).Database ?? "";
            if (!database.EndsWith("_test"))
            {
                throw new InvalidOperationException(
                    $"Integraatiotestit vaativat testikannan (nimi päättyy _test), nyt: '{database}'");
            }

            // Sama kuin ajaisi komentoriviltä: dotnet ef database update
            
            // MigrateAsync luo tietokannan, jos sitä ei vielä ole, ja ajaa kaikki puuttuvat
            // migraatiot (API/Migrations-kansio). Näin testikannan rakenne on aina täsmälleen
            // sama kuin sovelluksen nykyinen malli, eikä kenenkään tarvitse muistaa päivittää
            // testikantaa käsin. Samalla testataan, että migraatiot ylipäätään toimivat.
            
            // "await using" tarkoittaa, että context suljetaan (DisposeAsync) automaattisesti
            // kun metodi päättyy, jolloin tietokantayhteys vapautetaan.
            await using var context = CreateContext();
            await context.Database.MigrateAsync();
        }

        // xUnit kutsuu tätä kerran, kun kaikki kokoelman testit on ajettu. Siivottavaa ei
        // ole, koska jokainen DataContext suljetaan heti käytön jälkeen eikä fixture pidä
        // yhteyksiä auki. Kantaa ei myöskään poisteta, jotta sen sisältöä voi tarvittaessa
        // tutkia testiajon jälkeen. Metodi on silti pakko toteuttaa, koska IAsyncLifetime
        // sitä vaatii; Task.CompletedTask on valmiiksi "valmis" tehtävä, eli "ei tehdä mitään".
        public Task DisposeAsync() => Task.CompletedTask;

        // factory, joka luo uuden DataContextin testikantaan.
        
        // Miksi uusi context joka kerta eikä yhtä jaettua?
        //   - DbContext ei ole säieturvallinen eikä sitä ole tarkoitettu pitkäikäiseksi.
        //   - DbContext muistaa lataamansa oliot (change tracker). Jos sama context
        //     jaettaisiin, testi voisi saada vastauksen välimuistista eikä kannasta, ja
        //     silloin testi ei oikeasti testaisi sitä mitä kantaan tallentui.
        //   - Tuotannossa ASP.NET Core luo uuden contextin jokaista HTTP-pyyntöä varten
        //     (scoped-elinkaari), joten tämä vastaa oikeaa käyttöä.
        
        // Kutsuja on vastuussa contextin sulkemisesta (using / await using).
        public DataContext CreateContext()
        {
            // DbContextOptionsBuilder kokoaa asetukset, jotka sovelluksessa tehtäisiin
            // Program.cs:ssä AddDbContext-kutsulla. Testeissä riippuvuuksien injektointia
            // (DI) ei ole käytössä, joten asetukset rakennetaan käsin.
            var options = new DbContextOptionsBuilder<DataContext>()
                .UseNpgsql(ConnectionString)
                .Options;

            return new DataContext(options);
        }

        // Tyhjentää kaikki taulut ja nollaa id-laskurit (RESTART IDENTITY).
        // Taulujen nimet luetaan EF:n mallista, joten uusi taulu tulee mukaan automaattisesti
        
        // Miksi tämä on tarpeen? Kaikki testit käyttävät SAMAA kantaa. Jos edellinen testi
        // jätti sinne rivejä, seuraava testi voisi löytää "ylimääräistä" dataa ja epäonnistua
        // (tai pahempaa: onnistua väärästä syystä). Tyhjentämällä kanta saadaan jokaiselle
        // testille sama, tunnettu lähtötilanne – juuri se, mitä fixture-sana tarkoittaa.
        
        // Miksi TRUNCATE eikä esim. DELETE tai kannan poistaminen ja luominen uudelleen?
        //   - TRUNCATE on PostgreSQL:ssä huomattavasti nopeampi kuin DELETE, koska se ei
        //     käy rivejä läpi yksitellen.
        //   - Kannan poistaminen ja migraatioiden ajaminen joka testille olisi hyvin hidasta.
        //   - RESTART IDENTITY nollaa automaattisesti kasvavat id-sarakkeet, joten ensimmäinen
        //     lisätty rivi saa aina id:n 1. Testit ovat näin ennustettavampia.
        //   - CASCADE tyhjentää myös tauluihin viiteavaimilla (foreign key) viittaavat rivit.
        //     Ilman sitä PostgreSQL kieltäytyisi tyhjentämästä taulua, johon toinen taulu viittaa.
        public async Task ResetDatabaseAsync()
        {
            await using var context = CreateContext();

            // context.Model on EF Coren sisäinen kuvaus tietokannan rakenteesta: mitkä
            // entiteetit (luokat) on olemassa ja mihin tauluihin ne tallentuvat.
            // Taulujen nimiä EI kirjoiteta tähän käsin, koska silloin uuden taulun lisääminen
            // vaatisi muistamaan myös tämän listan päivittämisen. Unohdus johtaisi testeihin,
            // jotka vuotavat dataa toisilleen – vaikeasti löydettävä virhe.
            var tables = context.Model.GetEntityTypes()
                .Select(t => t.GetTableName())
                // Kaikilla entiteeteillä ei ole omaa taulua (esim. viewit),
                // jolloin GetTableName palauttaa null. Ne jätetään pois.
                .Where(name => name != null)
                // Useampi entiteetti voi tallentua samaan tauluun (esim. perintä, TPH),
                // joten sama taulun nimi poistetaan duplikaateista.
                .Distinct()
                // Nimet lainausmerkkeihin, koska EF luo taulut isoilla alkukirjaimilla
                // (esim. "Loans"). PostgreSQL muuttaisi nimet ilman lainausmerkkejä pieniksi
                // kirjaimiksi, jolloin Loans -> loans eikä taulua löytyisi.
                .Select(name => $"\"{name}\"");

            // Kaikki taulut tyhjennetään YHDELLÄ lauseella. Se on nopeampaa kuin taulu
            // kerrallaan, eikä taulujen järjestyksellä ole väliä viiteavaimien kannalta.
            
            // HUOM: SQL:n kokoaminen merkkijonoista on yleensä vaarallista (SQL-injektio),
            // mutta tässä nimet tulevat omasta EF-mallistamme eivätkä käyttäjän syötteestä,
            // joten se on turvallista. Taulujen nimiä ei myöskään voi antaa SQL-parametreina.
            var sql = $"TRUNCATE TABLE {string.Join(", ", tables)} RESTART IDENTITY CASCADE";
            await context.Database.ExecuteSqlRawAsync(sql);
        }
    }

    // Kaikki tähän kokoelmaan kuuluvat testiluokat jakavat saman PostgresFixturen,
    // ja xUnit ajaa ne peräkkäin, jotta testit eivät siivoa toistensa rivejä kesken ajon
    
    // xUnitissa on kaksi tapaa jakaa fixture:
    // IClassFixture<T>:      fixture jaetaan YHDEN testiluokan testien kesken.
    // ICollectionFixture<T>: fixture jaetaan KAIKKIEN samaan kokoelmaan (collection) kuuluvien testiluokkien kesken.
    
    // Tässä käytetään kokoelmaa kahdesta syystä:
    //   1. Migraatiot ajetaan vain kerran koko testiajon aikana, vaikka integraatiotestiluokkia
    //      olisi monta.
    //   2. xUnit ajaa oletuksena ERI testiluokat rinnakkain. Koska kaikki käyttävät samaa
    //      kantaa, rinnakkain ajettava testi voisi tyhjentää kannan toisen testin alta kesken
    //      kaiken. Saman kokoelman testiluokat xUnit ajaa aina peräkkäin, mikä estää tämän.
    //
    // Luokka on tyhjä: sitä ei koskaan luoda eikä kutsuta. Se on olemassa vain, jotta
    // attribuutille [CollectionDefinition] ja rajapinnalle ICollectionFixture olisi paikka,
    // josta xUnit ne löytää. 
    [CollectionDefinition(Name)]
    public class PostgresCollection : ICollectionFixture<PostgresFixture>
    {
        // Kokoelman nimi vakiona, jotta sama merkkijono ei toistu käsin kirjoitettuna
        // monessa paikassa. Kirjoitusvirhe ("Postgress") loisi muuten hiljaa uuden,
        // erillisen kokoelman ilman fixturea, ja virhettä olisi vaikea huomata.
        public const string Name = "Postgres";
    }

    // Yhteinen pohjaluokka integraatiotesteille.
    // Trait mahdollistaa yksikkö- ja integraatiotestien ajamisen erikseen: 
    // dotnet test --filter "Category!=Integration"   
    // (yksikkötestit) dotnet test --filter "Category=Integration"    (integraatiotestit)
    
    // Miksi ajaa erikseen? Yksikkötestit ovat nopeita eivätkä tarvitse mitään ulkoista.
    // Integraatiotestit tarvitsevat käynnissä olevan PostgreSQL:n (docker compose up db).
    // Kehittäjä voi siis ajaa yksikkötestit usein ja integraatiotestit harvemmin.
    
    // Miksi pohjaluokka? Ilman sitä jokaiseen integraatiotestiluokkaan pitäisi muistaa
    // kirjoittaa samat attribuutit, sama konstruktori ja sama siivouskutsu. Pohjaluokasta
    // perimällä riittää yksi rivi:
    //   public class LoanServiceIntegrationTests(PostgresFixture fixture) : IntegrationTestBase(fixture)
    // Attribuutit [Collection] ja [Trait] periytyvät aliluokille.
    
    // abstract: luokasta ei voi tehdä oliota suoraan, koska se ei itse sisällä testejä.
    //
    // (PostgresFixture fixture) luokan nimen perässä on C# 12:n "primary constructor".
    // xUnit huomaa, että konstruktori tarvitsee PostgresFixturen, ja antaa sille kokoelman
    // jaetun fixture-olion automaattisesti (riippuvuuksien injektointi).
    
    
    //  Mikä  [Trait] JA MIKSI SE EI OLE RAJAPINNAN (INTERFACE) KALTAINEN?
    //  Sana "trait" voi hämätä: esim. Rustissa ja PHP:ssä trait on kielen
    //  ominaisuus, joka muistuttaa rajapintaa (se määrittelee metodeja, jotka tyypin pitää
    //  toteuttaa tai jotka se saa käyttöönsä). xUnitin [Trait] on jotain aivan muuta:
    //  se on pelkkä tunniste joka liimataan testiin. 
    
    //  Koodi itse ei käytä sitä mitenkään; jokin muu ohjelma (tässä testiajuri) lukee sen
    //  reflektiolla. Kirjoitusasu [Trait] on lyhenne luokasta TraitAttribute – C# sallii
    //  "Attribute"-päätteen pois jättämisen.
    //
    
    [Collection(PostgresCollection.Name)]
    [Trait("Category", "Integration")]
    public abstract class IntegrationTestBase(PostgresFixture fixture) : IAsyncLifetime
    {
        // Aliluokat käyttävät fixturea tämän kautta, esim. Fixture.CreateContext().
        // protected: näkyy vain tälle luokalle ja siitä periytyville testiluokille.
        protected PostgresFixture Fixture { get; } = fixture;

        // Jokainen testi alkaa tyhjästä kannasta, jotta testit eivät vaikuta toisiinsa
        // eivätkä ole ajojärjestyksestä riippuvia. Siivous tehdään ennen testiä, jotta
        // kesken kaatunut ajo ei jätä rivejä seuraavalle
        
        // Huomaa ero fixtureen: PostgresFixture.InitializeAsync ajetaan KERRAN koko
        // kokoelmalle, mutta tämä InitializeAsync ajetaan ENNEN JOKAISTA TESTIÄ, koska
        // xUnit luo testiluokasta uuden olion jokaista testimetodia varten.
        
        // Miksi siivous testin ALUSSA eikä lopussa? Jos testi kaatuu tai testiajo keskeytetään
        // (esim. debuggerissa), lopussa oleva siivous jäisi tekemättä. Alussa tehtynä
        // jokainen testi varmistaa itse oman lähtötilanteensa. Lisäksi kantaan jäänyt data
        // on hyödyllistä: viimeisen testin rivejä voi tutkia kannasta ajon jälkeen.
        
        // virtual: aliluokka voi ylikirjoittaa metodin, jos se haluaa esim. lisätä
        // kantaan yhteistä alkudataa. Silloin kannattaa ensin kutsua base.InitializeAsync().
        public virtual Task InitializeAsync() => Fixture.ResetDatabaseAsync();

        // Testin jälkeen ei siivota mitään, koska siivous tehdään seuraavan testin alussa.
        public virtual Task DisposeAsync() => Task.CompletedTask;
    }
}
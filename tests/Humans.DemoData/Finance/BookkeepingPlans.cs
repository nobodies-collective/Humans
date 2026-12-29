namespace Humans.DemoData.Finance;

/// <summary>A company the association buys from. <paramref name="Name"/> is how the bookkeeper typed it.</summary>
internal sealed record SupplierPlan(string Name, string City, string? TradeName = null);

/// <summary>
/// A bill <paramref name="From"/> a supplier, dated <paramref name="Day"/>. <paramref name="Net"/> is before
/// <paramref name="Vat"/> percent of tax. <paramref name="For"/> is the budget category it belongs to, if any.
/// </summary>
internal sealed record BillPlan(string From, int Day, string Text, decimal Net, int Vat, string? For)
{
    /// <summary>Where it is booked when no category says so. Null as well: the bookkeeper left it open.</summary>
    public int? Account { get; init; }

    /// <summary>Days until it is paid from the bank. Null: it is still open.</summary>
    public int? PaidAfter { get; init; } = 14;

    /// <summary>The part that is paid, when it isn't all.</summary>
    public decimal? Paid { get; init; }

    /// <summary>A professional's bill leaves this percent for the tax office.</summary>
    public int Withheld { get; init; }

    public string? Tag { get; init; }

    public bool IsDraft { get; init; }
}

/// <summary>What the association's bookkeeper writes in Holded without anybody asking.</summary>
internal static class BookkeepingPlans
{
    public const int TicketSales = 72100001;
    public const int BusSales = 75900001;
    public const int IceSales = 75900002;
    public const int WaterSales = 75900003;
    public const int ContainerSales = 75900004;
    public const int BarrioSales = 75900005;
    public const int PowerSales = 75900006;
    public const int ToiletSales = 75900007;
    public const int WaterCosts = 62900135;
    public const int BusCosts = 62900130;
    public const int IceCosts = 62900134;
    public const int PowerCosts = 62900131;
    public const int ToiletCosts = 62900132;
    public const int ContainerCosts = 62900133;
    public const int PowerUsed = 62990001;
    public const int ContainersUsed = 62990008;
    public const int IceUsed = 62990009;
    public const int WaterUsed = 62990010;
    public const int Advisers = 62300000;
    public const int Rent = 62100000;
    public const int BankFees = 62600000;
    public const int CardFees = 62600001;
    public const int Servers = 62900001;
    public const int Water = 62800000;
    public const int Dues = 72000000;
    public const int Gifts = 74000000;
    public const int OwnTools = 21300000;
    public const int Wear = 68100000;
    public const int WornOff = 28100000;
    public const int Fund = 10100000;
    public const int Earlier = 12000000;
    public const int LowTaxCollected = 47700010;
    public const int TaxCollected = 47700021;
    public const int TaxToPay = 47500000;
    public const int TaxToGetBack = 47000000;
    public const int OldTicketShop = 44100009;
    public const int BarrioDebtors = 43000001;

    public static readonly IReadOnlyList<(int Number, string Name)> Chart =
    [
        (Fund, "Fondo social"),
        (Earlier, "Remanente"),
        (12900000, "Resultado del ejercicio"),
        (OwnTools, "Maquinaria y utillaje"),
        (WornOff, "Amortización acumulada del inmovilizado material"),
        (BarrioDebtors, "Barrios, pagos pendientes"),
        (44100001, "Stripe Entradas"),
        (44100002, "Stripe Autobuses"),
        (44100003, "Stripe Tienda"),
        (44100004, "Stripe Hielo"),
        (OldTicketShop, "Taquilla antigua"),
        (TaxToGetBack, "Hacienda Pública, deudora por IVA"),
        (47200021, "IVA soportado"),
        (TaxToPay, "Hacienda Pública, acreedora por IVA"),
        (47510000, "Hacienda Pública, acreedora por retenciones"),
        (LowTaxCollected, "IVA repercutido 10%"),
        (TaxCollected, "IVA repercutido 21%"),
        (57000000, "Caja"),
        (57200001, "Banco"),
        (57200002, "Banco, ahorro"),
        (57200003, "Pleo"),
        (Rent, "Arrendamientos y cánones"),
        (Advisers, "Servicios de profesionales independientes"),
        (BankFees, "Servicios bancarios"),
        (CardFees, "Comisiones de Stripe"),
        (Water, "Suministros"),
        (62900000, "Otros servicios"),
        (Servers, "Servidores y dominios"),
        (62900109, "Dept - Creativity"),
        (62900112, "Dept - Infrastructure"),
        (62900113, "Dept - LNT"),
        (62900114, "Dept - La Cantina"),
        (62900115, "Dept - NoInfo"),
        (62900116, "Dept - Participant Wellness"),
        (62900117, "Dept - Power"),
        (62900118, "Dept - Production"),
        (WaterCosts, "Agua, coste"),
        (BusCosts, "Autobuses, coste"),
        (PowerCosts, "Energía, coste"),
        (ToiletCosts, "Cabinas, coste"),
        (ContainerCosts, "Contenedores, coste"),
        (IceCosts, "Hielo, coste"),
        (PowerUsed, "Repercusión de energía"),
        (ContainersUsed, "Repercusión de contenedores"),
        (IceUsed, "Repercusión de hielo"),
        (WaterUsed, "Repercusión de agua"),
        (Wear, "Amortización del inmovilizado material"),
        (Dues, "Cuotas de asociados y afiliados"),
        (TicketSales, "Entradas"),
        (Gifts, "Donaciones"),
        (BusSales, "Autobuses, venta de plazas"),
        (IceSales, "Hielo, ventas"),
        (WaterSales, "Agua, ventas"),
        (ContainerSales, "Contenedores, alquiler"),
        (BarrioSales, "Barrios, servicios"),
        (PowerSales, "Energía, ventas"),
        (ToiletSales, "Cabinas, ventas"),
    ];

    /// <summary>From before the association had a site of its own.</summary>
    public static readonly (int Number, string Name) Retired = (62100001, "Alquiler del almacén viejo");

    /// <summary>Has lines but is no longer in the chart.</summary>
    public static readonly (int Number, string Name) Deleted = (62100002, "Alquiler del almacén nuevo");

    private const string Fences = "Vallas Moncayo S.L.";
    private const string FencesAgain = "Vallas Moncayo";
    private const string Toilets = "Aseos Portátiles Ribera";
    private const string Generators = "Energía Tormo Alquileres";
    private const string Vans = "Furgonetas Cierzo";
    private const string Insurance = "Seguros Almenara";
    private const string Radios = "Radio Enlace Norte";
    private const string Signs = "Rótulos La Pajarita";
    private const string Hardware = "Ferretería Casa Julián";
    public const string Adviser = "Gestoría Lacasta";
    private const string Storage = "Trastero Río Gállego";
    private const string Wristbands = "Pulseras Dédalo";
    private const string Tents = "Carpas Valdeón";
    private const string Awnings = "Toldos del Cinca";
    public const string Cranes = "Grúas Pardina";
    private const string Coaches = "Autocares Hermanos Lafuente";
    private const string IceFactory = "Hielos del Jalón";
    private const string Printer = "Imprenta Tipo Móvil";
    private const string Bicycles = "Taller Bici Errante";
    private const string Rice = "Arroces La Barraca";
    private const string Council = "Ayuntamiento de Valdearenas del Monte";
    private const string Engineers = "Ingeniería Páramo";
    private const string Wells = "Aguas de la Sierra Baja";

    public static readonly IReadOnlyList<SupplierPlan> Suppliers =
    [
        new(Fences, "Tarazona", "Vallas Moncayo"), new(FencesAgain, "Tarazona"), new(Toilets, "Alagón"), new(Generators, "Teruel"),
        new(Vans, "Zaragoza"), new(Insurance, "Madrid", "Almenara Correduría"), new(Radios, "Huesca"), new(Signs, "Zaragoza"),
        new(Hardware, "Zaragoza"), new(Adviser, "Zaragoza"), new(Storage, "Zaragoza"), new(Wristbands, "Reus"),
        new(Tents, "Soria"), new(Cranes, "Caspe"), new(Coaches, "Barcelona"), new(IceFactory, "Calatayud"), new(Printer, "Huesca"),
        new(Bicycles, "Zaragoza"), new(Rice, "Sueca"), new(Council, "Valdearenas del Monte"), new(Engineers, "Pamplona"), new(Wells, "Alcañiz"),
        new(Awnings, "Monzón"),
    ];

    /// <summary>One contact for every shop that was paid by card.</summary>
    public const string CardShops = "Compras con tarjeta Pleo";

    private const string Gate = "Gate";
    private const string Infrastructure = "Infrastructure";
    private const string Power = "Power";
    private const string Production = "Production & Logistics";
    private const string Site = "Site Operations";
    private const string Wellness = "Participant Wellness";
    private const string Permits = "Insurance and permits";

    public static readonly IReadOnlyList<BillPlan> Bills =
    [
        new(Hardware, -727, "Alargadores y bases múltiples", 198.30m, 21, Power),
        new(Rice, -726, "Paella para sesenta", 531.80m, 10, "Food"),

        new(Insurance, -432, "Responsabilidad civil del evento", 4380m, 0, Permits),
        new(Wristbands, -410, "Pulseras de tela, 900 unidades", 290m, 21, Gate),
        new(Council, -408, "Tasa por ocupación de monte público", 1650m, 0, Permits),
        new(Printer, -405, "Mapas y programa de mano", 176m, 21, Gate),
        new(Fences, -398, "Alquiler de vallado, 1.800 metros", 8480m, 21, Infrastructure),
        new(Cranes, -392, "Descarga de contenedores", 1150m, 21, Infrastructure),
        new(Signs, -391, "Señales de caminos y barrios", 838m, 21, Site),
        new(Vans, -386, "Alquiler de cuatro furgonetas, dos semanas", 5690m, 21, Production),
        new(Radios, -384, "Alquiler de ocho emisoras", 935m, 21, Gate),
        new(Tents, -379, "Carpa de 12 x 8 con suelo", 2340m, 21, Wellness),
        new(Toilets, -377, "Alquiler de 34 aseos y vaciados", 6450m, 21, Infrastructure),
        new(Generators, -373, "Alquiler de dos grupos electrógenos", 5620m, 21, Power),
        new(Hardware, -371, "Escobas, bolsas y guantes", 301.98m, 21, Site),
        new(Coaches, -364, "Dos autocares Barcelona, ida y vuelta", 1980m, 10, For: null) { Account = BusCosts },
        new(Rice, -363, "Comida del equipo de montaje", 1240m, 10, Site),
        new(IceFactory, -358, "Doce toneladas de hielo", 3150m, 10, For: null) { Account = IceCosts },
        new(Cranes, -356, "Recogida de contenedores", 1150m, 21, Infrastructure),
        new(Bicycles, -350, "Reparación de doce bicicletas", 214m, 21, Site),

        new(Hardware, -101, "Herramienta para reponer", 412.50m, 21, Site),
        new(Printer, -99, "Carteles de la venta de entradas", 84m, 21, Gate),
        new(Insurance, -96, "Responsabilidad civil, primer pago", 2400m, 0, Permits),
        new(Fences, -93, "Vallado, reserva del 30%", 2850m, 21, Infrastructure),
        new(FencesAgain, -92, "Reserva de vallado 30%", 2850m, 21, Infrastructure) { PaidAfter = null },
        new(Engineers, -91, "Plan de autoprotección", 950m, 21, Permits) { Withheld = 15 },
        new(Vans, -90, "Furgonetas, reserva", 720m, 21, Production),
        new(Generators, -88, "Banco de baterías", 3930m, 21, Power) { PaidAfter = 10 },
        new(Hardware, -86, "Cables y cajas de conexiones", 1310m, 21, Power),
        new(Tents, -82, "Presupuesto P-2207, carpa grande", 4800m, 21, Wellness) { PaidAfter = null },
        new(Wells, -81, "Acometida de agua, estudio", 320m, 21, For: null) { Account = Water, PaidAfter = null },
        new(Wells, -81, "Análisis del pozo", 96m, 21, For: null) { Account = Water, PaidAfter = null, Tag = "pozo" },
        new(Toilets, -80, "Aseos, reserva", 1900m, 21, Infrastructure) { PaidAfter = 3, Paid = 1000m },
        new(Wristbands, -79, "Pulseras, muestras y plancha", 159.70m, 21, Gate) { PaidAfter = 5 },
        new(Hardware, -78, "Candados y cadena", 151.57m, 21, Site) { PaidAfter = null },
        new(Storage, -77, "Un trastero más, dos meses", 60m, 21, For: null) { PaidAfter = null },
        new(Signs, -77, "Letras de madera", 245m, 21, For: null) { PaidAfter = null, Tag = "art-lights" },
        new(Council, -76, "Tasa por ocupación de monte público", 1900m, 0, Permits) { PaidAfter = null },
        new(Tents, -74, "Toldos para la cola de la puerta", 1180m, 21, Gate) { PaidAfter = null, IsDraft = true },
        new(Awnings, -74, "Presupuesto de toldos para la entrada", 1290m, 21, Gate) { PaidAfter = null, IsDraft = true },
    ];

    /// <summary>What the shop that sold tickets before the app did sent over, tax included.</summary>
    public static readonly IReadOnlyList<(int Day, decimal Amount)> OldTicketSales = [(-470, 18400m), (-430, 19600m), (-385, 11300m)];

    /// <summary>What each card balance in Holded is called in the app's mirror of Stripe, and where its sales are booked. The app books the Store's.</summary>
    public static readonly IReadOnlyList<(int Account, string Stripe, int? Income, int VatPercent)> Tills =
    [
        (44100001, Host.PretendStripe.Tickets, TicketSales, 10),
        (44100002, Host.PretendStripe.Buses, BusSales, 10),
        (44100003, Host.PretendStripe.Store, null, 21),
        (44100004, Host.PretendStripe.Ice, IceSales, 10),
    ];
}

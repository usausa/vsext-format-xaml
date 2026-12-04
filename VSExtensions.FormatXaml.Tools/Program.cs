if (args is ["--version"])
{
    Console.WriteLine(typeof(Program).Assembly.GetName().Version);
    return 0;
}

Console.Error.WriteLine("Format XAML is not implemented yet.");
return 2;

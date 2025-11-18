@extends('layouts.app')

@section('content')
    <h1>Pending Payments</h1>
    <ul>
        @foreach($pendingPayments as $payment)
            <li>{{ $payment }}</li>
        @endforeach
    </ul>
@endsection 